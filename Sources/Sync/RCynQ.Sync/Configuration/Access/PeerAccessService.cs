using RCynQ.Core.Abstractions.Repositories;
using RCynQ.Core.Api;
using RCynQ.Core.Config;
using RCynQ.Core.Enums;
using RCynQ.Localization;
using RCynQ.Ssh.Keys;
using RCynQ.Ssh.Keys.AuthorizedKeys;
using RCynQ.Sync.Enrollment;

namespace RCynQ.Sync.Configuration.Access;

/// <summary>
/// Allows the imported neighbours to connect to this node by writing restricted lines into the <c>authorized_keys</c>
/// file of the local SSH server, together with the one-time keys of the open invitations; the lines of closed
/// invitations are removed.
/// </summary>
public sealed class PeerAccessService
{
    /// <summary>The local node.</summary>
    private readonly NodeConfig _node;

    /// <summary>The node options.</summary>
    private readonly SyncBridgeOptions _options;

    /// <summary>The peer repository.</summary>
    private readonly IPeerRepository _peers;

    /// <summary>The link repository, whose routes name the other addresses of the neighbours; <see langword="null"/> when unknown.</summary>
    private readonly IChainLinkRepository? _links;

    /// <summary>The authorized keys file.</summary>
    private readonly AuthorizedKeysManager _keys;

    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The tickets of the invitations, or <see langword="null"/> when the node writes no enrollment keys.</summary>
    private readonly IEnrollmentTicketRepository? _tickets;

    /// <summary>The command of the enrollment keys, or <see langword="null"/> when the node writes none.</summary>
    private readonly IEnrollmentCommandSource? _enrollment;

    /// <summary>The clock that decides which tickets are open and gives the local time zone.</summary>
    private readonly TimeProvider _time;

    /// <summary>The keys of forgotten neighbours whose lines still have to go, or <see langword="null"/> when none are kept.</summary>
    private readonly RevokedAccessStore? _revoked;

    /// <summary>
    /// Initializes a new instance of the <see cref="PeerAccessService"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="node">The local node.</param>
    /// <param name="options">The node options.</param>
    /// <param name="peers">The peer repository.</param>
    /// <param name="keys">The authorized keys file.</param>
    /// <param name="links">The link repository, whose routes name the other addresses of the neighbours; <see langword="null"/> uses the one address of each neighbour.</param>
    /// <param name="tickets">The tickets of the invitations; <see langword="null"/> writes no enrollment keys.</param>
    /// <param name="enrollment">The command of the enrollment keys; <see langword="null"/> writes no enrollment keys.</param>
    /// <param name="time">The clock; <see cref="TimeProvider.System"/> when <see langword="null"/>.</param>
    /// <param name="revoked">The keys of forgotten neighbours whose lines still have to go; <see langword="null"/> when none are kept.</param>
    public PeerAccessService(
        ILocalizer localizer,
        NodeConfig node,
        SyncBridgeOptions options,
        IPeerRepository peers,
        AuthorizedKeysManager keys,
        IChainLinkRepository? links = null,
        IEnrollmentTicketRepository? tickets = null,
        IEnrollmentCommandSource? enrollment = null,
        TimeProvider? time = null,
        RevokedAccessStore? revoked = null)
    {
        _revoked = revoked;
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _node = node ?? throw new ArgumentNullException(nameof(node));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _peers = peers ?? throw new ArgumentNullException(nameof(peers));
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _links = links;
        _tickets = tickets;
        _enrollment = enrollment;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>
    /// Writes the lines for all neighbours that need access and for the open invitations; lines of other keys are kept,
    /// lines of closed invitations are removed, and so are the lines of neighbours that no longer have access: forgotten
    /// ones, ones no link leads to, and neighbours of a Relay that have nothing left to reach.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The result; when administrator rights are needed nothing is written.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is not writable.</exception>
    /// <exception cref="ArgumentException">The enrollment command cannot be written into a line safely.</exception>
    public async Task<PeerAccessResult> ApplyAsync(CancellationToken cancellationToken = default)
    {
        // Neighbours of a node without an SSH server connect to its TLS port; no SSH server reads authorized_keys here.
        if (_options.Endpoint.Mode == EndpointMode.Direct)
        {
            return new PeerAccessResult(
                false, false, _keys.FilePath, 0, Array.Empty<string>(), Array.Empty<string>(),
                _localizer.Get("Access.NoSshServer"));
        }

        var peers = await _peers.GetAllAsync(cancellationToken);
        var links = _links is null ? null : await _links.GetAllAsync(cancellationToken);
        var plan = PeerAccessPlanner.Plan(_node, _options.ListenPort, peers, links);
        var missing = plan.MissingKeys.Select(peer => peer.Id.Value).ToArray();
        var waiting = plan.WaitingForCounterpart.Select(peer => peer.Id.Value).ToArray();
        var enrollment = await EnrollmentLinesAsync(cancellationToken);
        var lines = plan.Entries.Select(entry => entry.Line).Concat(enrollment.Select(item => item.Line)).ToArray();
        var keep = enrollment.Select(item => item.Blob).ToHashSet(StringComparer.Ordinal);

        var revoked = _revoked is null ? new Dictionary<string, string>() : await _revoked.ListAsync(cancellationToken);
        var stale = StaleBlobs(peers, plan, revoked.Values);

        if (lines.Length == 0 && stale.Count == 0)
        {
            // The one-time keys of closed invitations still go; the SSH server refuses them after their expiry anyway.
            if (_keys.CanWrite)
            {
                await _keys.RemoveEnrollmentLinesAsync(keep, cancellationToken);
                await ForgetUnlinkedAsync(peers, links, cancellationToken);
            }

            return new PeerAccessResult(false, false, _keys.FilePath, 0, missing, waiting, _localizer.Get("Access.NobodyNeedsAccess"));
        }

        if (!_keys.CanWrite)
        {
            var toRevoke = await CountStaleWithoutRightsAsync(stale, revoked.Count, cancellationToken);
            if (lines.Length == 0 && toRevoke == 0)
            {
                return new PeerAccessResult(false, false, _keys.FilePath, 0, missing, waiting, _localizer.Get("Access.NobodyNeedsAccess"));
            }

            return new PeerAccessResult(false, true, _keys.FilePath, lines.Length, missing, waiting,
                _localizer.Format("Access.NeedsAdmin", _keys.FilePath)) { RevokedCount = toRevoke };
        }

        var changed = lines.Length == 0 ? 0 : await _keys.UpsertAsync(lines, cancellationToken);
        var removed = await _keys.RemoveKeysAsync(stale, cancellationToken);
        changed += removed + await _keys.RemoveEnrollmentLinesAsync(keep, cancellationToken);
        if (_revoked is not null && revoked.Count > 0)
        {
            await _revoked.RemoveAsync(revoked.Keys, cancellationToken);
        }

        await ForgetUnlinkedAsync(peers, links, cancellationToken);

        var message = lines.Length > 0
            ? _localizer.Format("Access.Allowed", lines.Length, _keys.FilePath, changed)
            : _localizer.Format("Access.Revoked", removed, _keys.FilePath);
        return new PeerAccessResult(lines.Length > 0 || removed > 0, false, _keys.FilePath, lines.Length, missing, waiting, message) { RevokedCount = removed };
    }

    /// <summary>
    /// Lists the keys whose lines have to leave the file: those of forgotten neighbours, and those of known neighbours
    /// that would connect to a node of this role but get no line now (no link leads to them, or a neighbour of a Relay
    /// has nothing left to reach). A key that gets a line stays.
    /// </summary>
    /// <param name="peers">The known neighbours.</param>
    /// <param name="plan">The lines planned for them.</param>
    /// <param name="revoked">The SSH public key lines of forgotten neighbours.</param>
    /// <returns>The key blobs.</returns>
    private HashSet<string> StaleBlobs(IReadOnlyList<PeerDescriptor> peers, PeerAccessPlan plan, IEnumerable<string> revoked)
    {
        var planned = plan.Entries.Select(entry => entry.Peer.Id).ToHashSet();
        var stale = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in revoked)
        {
            AddBlob(stale, key);
        }

        foreach (var peer in peers.Where(peer => PeerAccessPlanner.Connects(_node.Role, peer.Role) && !planned.Contains(peer.Id)))
        {
            AddBlob(stale, peer.SshPublicKey);
        }

        foreach (var entry in plan.Entries)
        {
            if (TryBlob(entry.Peer.SshPublicKey) is { } blob)
            {
                stale.Remove(blob);
            }
        }

        return stale;
    }

    /// <summary>
    /// Forgets, together with their keys, the neighbours that would connect to a node of this role but that no link leads
    /// to any more: an earlier version kept them when their link was removed, and they stayed trusted. Their lines have
    /// just left the file. Cards of other roles, stored without a link on purpose, stay.
    /// </summary>
    /// <param name="peers">The known neighbours.</param>
    /// <param name="links">The links of the node, or <see langword="null"/> when they are not known.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task representing the operation.</returns>
    private async Task ForgetUnlinkedAsync(IReadOnlyList<PeerDescriptor> peers, IReadOnlyList<ChainLinkConfig>? links, CancellationToken cancellationToken)
    {
        if (links is null)
        {
            return;
        }

        var linked = links.Select(link => link.Peer.Id).ToHashSet();
        foreach (var peer in peers.Where(peer => PeerAccessPlanner.Connects(_node.Role, peer.Role) && !linked.Contains(peer.Id)))
        {
            await _peers.DeleteUnlinkedAsync(peer.Id, cancellationToken);
        }
    }

    /// <summary>
    /// Finds out, without the rights to write the file, how many lines would have to leave it.
    /// </summary>
    /// <param name="stale">The keys whose lines have to leave.</param>
    /// <param name="revokedCount">The number of forgotten neighbours whose keys are kept until their lines are gone.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// The number of lines; at least 1 while a forgotten neighbour is kept, since its line cannot be ruled out. A file
    /// that cannot even be read without the rights counts as holding no line of a neighbour that is merely not linked:
    /// asking for the rights on every look would never end, and such a neighbour is no longer trusted anyway.
    /// </returns>
    private async Task<int> CountStaleWithoutRightsAsync(IReadOnlySet<string> stale, int revokedCount, CancellationToken cancellationToken)
    {
        int present;
        try
        {
            present = await _keys.CountKeysAsync(stale, cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            present = 0;
        }

        return revokedCount > 0 ? Math.Max(present, 1) : present;
    }

    /// <summary>
    /// Removes the lines this node wrote for its neighbours and for its invitations, open or closed, as before a reset of
    /// the node. Lines of other keys stay, those another RCynQ node of this account wrote too.
    /// </summary>
    /// <param name="keepBlobs">
    /// Keys whose lines stay even though this node knows them: those another Workstation profile of this computer still
    /// needs. <see langword="null"/> keeps none.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The result; when the file needs administrator rights nothing is written and the result says so.</returns>
    /// <exception cref="IOException">The file could not be read or written.</exception>
    public async Task<AccessRevocationResult> RevokeAsync(IReadOnlySet<string>? keepBlobs = null, CancellationToken cancellationToken = default)
    {
        var blobs = await CollectKeyBlobsAsync(cancellationToken);
        if (keepBlobs is not null)
        {
            blobs.ExceptWith(keepBlobs);
        }

        int present;
        try
        {
            present = await _keys.CountKeysAsync(blobs, cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            return new AccessRevocationResult(_keys.FilePath, 0, NeedsElevation: true);
        }

        if (present == 0)
        {
            return new AccessRevocationResult(_keys.FilePath, 0, NeedsElevation: false);
        }

        if (!_keys.CanWrite)
        {
            return new AccessRevocationResult(_keys.FilePath, 0, NeedsElevation: true);
        }

        var removed = await _keys.RemoveKeysAsync(blobs, cancellationToken);
        return new AccessRevocationResult(_keys.FilePath, removed, NeedsElevation: false);
    }

    /// <summary>
    /// Collects the keys whose lines this node wrote: of its neighbours, of its invitations and of the neighbours whose
    /// access it took away. <see cref="RevokeAsync"/> removes the lines of exactly these keys.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The blobs of the keys (the Base64 part of a public key line).</returns>
    public async Task<HashSet<string>> CollectKeyBlobsAsync(CancellationToken cancellationToken = default)
    {
        var blobs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var peer in await _peers.GetAllAsync(cancellationToken))
        {
            AddBlob(blobs, peer.SshPublicKey);
        }

        if (_tickets is not null)
        {
            foreach (var ticket in await _tickets.GetAllAsync(cancellationToken))
            {
                AddBlob(blobs, ticket.EnrollmentKey);
            }
        }

        var revoked = _revoked is null ? new Dictionary<string, string>() : await _revoked.ListAsync(cancellationToken);
        foreach (var key in revoked.Values)
        {
            AddBlob(blobs, key);
        }

        return blobs;
    }

    /// <summary>
    /// Adds the blob of a public key line to a set; a missing or unreadable key adds nothing.
    /// </summary>
    /// <param name="blobs">The set.</param>
    /// <param name="publicKey">The OpenSSH public key line, or <see langword="null"/>.</param>
    private static void AddBlob(HashSet<string> blobs, string? publicKey)
    {
        if (TryBlob(publicKey) is { } blob)
        {
            blobs.Add(blob);
        }
    }

    /// <summary>
    /// Reads the blob of a public key line.
    /// </summary>
    /// <param name="publicKey">The OpenSSH public key line, or <see langword="null"/>.</param>
    /// <returns>The blob, or <see langword="null"/> for a missing or unreadable key.</returns>
    private static string? TryBlob(string? publicKey)
    {
        if (string.IsNullOrWhiteSpace(publicKey))
        {
            return null;
        }

        try
        {
            return SshPublicKey.Parse(publicKey).Blob;
        }
        catch (FormatException)
        {
            // A key that cannot be read was never written into the file by this node either.
            return null;
        }
    }

    /// <summary>
    /// Builds the lines of the one-time keys of the open invitations.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The lines with the blobs of their keys; empty when the node writes no enrollment keys.</returns>
    private async Task<IReadOnlyList<(string Line, string Blob)>> EnrollmentLinesAsync(CancellationToken cancellationToken)
    {
        var command = _enrollment?.GetCommand();
        if (_tickets is null || command is null)
        {
            return Array.Empty<(string, string)>();
        }

        var now = _time.GetUtcNow();
        var open = (await _tickets.GetAllAsync(cancellationToken)).Where(ticket => ticket.IsOpen(now) && ticket.EnrollmentKey is not null);
        return open
            .Select(ticket =>
            {
                var key = SshPublicKey.Parse(ticket.EnrollmentKey!);
                var expires = TimeZoneInfo.ConvertTime(ticket.ExpiresAtUtc, _time.LocalTimeZone).DateTime;
                return (AuthorizedKeysManager.BuildEnrollmentLine(key, command, OperatingSystem.IsWindows(), expires, ticket.Id), key.Blob);
            })
            .ToArray();
    }
}

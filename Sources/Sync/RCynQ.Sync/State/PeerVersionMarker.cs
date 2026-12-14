using RCynQ.Core.Enums;
using RCynQ.Core.Patches;
using RCynQ.Core.State;

namespace RCynQ.Sync.State;

/// <summary>
/// Tells for a changed file the neighbour already has whether this node sent that version or received it: the sync
/// base follows both ways, so its agreement alone does not tell the direction, the history of the patches does.
/// </summary>
public static class PeerVersionMarker
{
    /// <summary>
    /// Marks the files the neighbour already has by the latest applied patch of the repository that carried them.
    /// </summary>
    /// <param name="changed">The changed files.</param>
    /// <param name="history">The recent patches, in any order.</param>
    /// <param name="isCurrentRepository">Tells whether a patch, by the name of its repository, belongs to the repository in use.</param>
    /// <returns>The files, those the neighbour has marked as sent, received or, without such a patch, unknown.</returns>
    public static IReadOnlyList<ChangedFile> Mark(IReadOnlyList<ChangedFile> changed, IReadOnlyList<PatchMetadata> history, Func<string?, bool> isCurrentRepository)
    {
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(isCurrentRepository);

        if (!changed.Any(file => file.AlreadySent))
        {
            return changed;
        }

        var ofRepository = history.Where(patch => patch.Commits is null && isCurrentRepository(patch.Repository)).ToArray();

        // A patch that changed the working trees of both nodes: applied as it came, or after its conflicts were resolved.
        // One pass over them, latest first: the first patch that carried a path decides its way.
        var ways = new Dictionary<string, PeerVersionKind>(StringComparer.Ordinal);
        AddWays(ways, ofRepository
            .Where(patch => patch.Status is PatchStatus.Applied or PatchStatus.ConflictResolved)
            .OrderByDescending(LocalTimeOf));

        // A patch still being processed has written its files before its outcome is recorded. It marks only the files no
        // applied patch decided, so one a crash left unfinished never outweighs those.
        AddWays(ways, ofRepository
            .Where(patch => patch.Status == PatchStatus.Pending)
            .OrderByDescending(patch => patch.CreatedAtUtc));

        return changed
            .Select(file => file.AlreadySent ? file with { PeerVersion = ways.GetValueOrDefault(file.Path, PeerVersionKind.Unknown) } : file)
            .ToArray();
    }

    /// <summary>
    /// Gets the time of a patch on the clock of this node: when this node recorded its outcome, or, for a patch this node
    /// made, when it made it. The time an incoming patch was made comes from the clock of the neighbour and is not
    /// weighed against the times of this node.
    /// </summary>
    /// <param name="patch">The patch.</param>
    /// <returns>The time; the earliest possible one when this node has none.</returns>
    private static DateTimeOffset LocalTimeOf(PatchMetadata patch)
        => patch.AppliedAtUtc ?? (patch.Direction == PatchDirection.Outgoing ? patch.CreatedAtUtc : DateTimeOffset.MinValue);

    /// <summary>
    /// Records the way of every path the patches carried that has no way yet.
    /// </summary>
    /// <param name="ways">The ways found so far, by path.</param>
    /// <param name="patches">The patches, the one that decides first.</param>
    private static void AddWays(Dictionary<string, PeerVersionKind> ways, IEnumerable<PatchMetadata> patches)
    {
        foreach (var patch in patches)
        {
            var way = patch.Direction == PatchDirection.Outgoing ? PeerVersionKind.Sent : PeerVersionKind.Received;
            foreach (var change in patch.Manifest)
            {
                ways.TryAdd(change.Path, way);
            }
        }
    }
}

using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using RCynQ.Core.Abstractions.Network;
using RCynQ.Core.Api;
using RCynQ.Core.Config;
using RCynQ.Core.Enums;
using RCynQ.Core.Exceptions;
using RCynQ.Localization;
using RCynQ.Ssh.Enums;
using RCynQ.Ssh.Keys.HostKeys;
using RCynQ.Sync.Endpoint;

namespace RCynQ.Sync.Reachability;

/// <summary>
/// Default <see cref="INeighborProbe"/>: opens the port of the neighbour, then asks the service it should run there to
/// show who it is.
/// </summary>
/// <remarks>
/// <para>
/// A neighbour with an SSH server must greet with an SSH banner, and its host keys, read with <c>ssh-keyscan</c>, must
/// hold the key pinned for it. A neighbour without one (<see cref="EndpointMode.Direct"/>) must present the pinned TLS
/// certificate and answer <see cref="ApiRoutes.HEALTH"/>, which its endpoint serves without a token.
/// </para>
/// <para>
/// Nothing is sent that a stranger could use: no link token, no key, only a TLS handshake and a request any client may
/// make.
/// </para>
/// </remarks>
public sealed class NeighborProbe : INeighborProbe
{
    /// <summary>The longest line read from the neighbour: an SSH banner or an HTTP status line fits easily.</summary>
    private const int MAX_LINE_LENGTH = 256;

    /// <summary>What an SSH server greets with.</summary>
    private const string SSH_BANNER_PREFIX = "SSH-";

    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>Reads the host keys of a neighbour with an SSH server.</summary>
    private readonly HostKeyVerifier _hostKeys;

    /// <summary>
    /// Initializes a new instance of the <see cref="NeighborProbe"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="hostKeys">Reads the host keys of a neighbour with an SSH server.</param>
    public NeighborProbe(ILocalizer localizer, HostKeyVerifier hostKeys)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _hostKeys = hostKeys ?? throw new ArgumentNullException(nameof(hostKeys));
    }

    /// <inheritdoc />
    public async Task<NeighborProbeResult> ProbeAsync(PeerDescriptor peer, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(peer);

        using var client = new TcpClient();
        if (!await ConnectAsync(client, peer.Host, peer.ReachablePort, timeout, cancellationToken))
        {
            return Result(NeighborAnswer.Unreachable, "Neighbor.Unreachable", peer);
        }

        var stream = client.GetStream();
        return peer.EndpointMode == EndpointMode.Direct
            ? await ProbeServiceAsync(stream, peer, timeout, cancellationToken)
            : await ProbeSshAsync(stream, peer, timeout, cancellationToken);
    }

    /// <summary>
    /// Opens a TCP connection.
    /// </summary>
    /// <param name="client">The client to connect.</param>
    /// <param name="host">The host.</param>
    /// <param name="port">The port.</param>
    /// <param name="timeout">How long the connection may take.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns><see langword="true"/> when the connection is open.</returns>
    private static async Task<bool> ConnectAsync(TcpClient client, string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            await client.ConnectAsync(host, port, limit.Token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks a neighbour with an SSH server: its banner, then its host key against the pinned one.
    /// </summary>
    /// <param name="stream">The open connection to its SSH port.</param>
    /// <param name="peer">The neighbour.</param>
    /// <param name="timeout">How long the banner may take.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns>The outcome.</returns>
    private async Task<NeighborProbeResult> ProbeSshAsync(NetworkStream stream, PeerDescriptor peer, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var banner = await ReadLineWithinAsync(stream, timeout, cancellationToken);
        if (banner is null || !banner.StartsWith(SSH_BANNER_PREFIX, StringComparison.Ordinal))
        {
            return Result(NeighborAnswer.PortOpen, "Neighbor.NoSsh", peer);
        }

        if (peer.HostKeyFingerprint is null)
        {
            return Result(NeighborAnswer.ServiceAnswers, "Neighbor.SshAnswers", peer);
        }

        HostKeyVerificationStatus status;
        try
        {
            status = (await _hostKeys.VerifyAsync(peer, cancellationToken)).Status;
        }
        catch (SyncBridgeException)
        {
            // ssh-keyscan is missing or timed out: the server answered, its key could not be read.
            status = HostKeyVerificationStatus.Unreachable;
        }

        return status switch
        {
            HostKeyVerificationStatus.Verified => Result(NeighborAnswer.NodeAnswers, "Neighbor.SshVerified", peer),
            HostKeyVerificationStatus.Mismatch => Result(NeighborAnswer.OtherNode, "Neighbor.SshOtherKey", peer),
            _ => Result(NeighborAnswer.ServiceAnswers, "Neighbor.SshKeyUnread", peer)
        };
    }

    /// <summary>
    /// Checks a neighbour without an SSH server: its pinned TLS certificate, then the answer of its service.
    /// </summary>
    /// <param name="stream">The open connection to its TLS port.</param>
    /// <param name="peer">The neighbour.</param>
    /// <param name="timeout">How long each step may take.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns>The outcome.</returns>
    private async Task<NeighborProbeResult> ProbeServiceAsync(NetworkStream stream, PeerDescriptor peer, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var presented = false;
        var pinned = false;
        await using var tls = new SslStream(stream, leaveInnerStreamOpen: true);
        var options = new SslClientAuthenticationOptions
        {
            TargetHost = peer.Host,
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
            {
                presented = certificate is not null;
                pinned = IsPinned(certificate, peer.TlsFingerprint);
                return pinned;
            }
        };

        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(timeout);
            await tls.AuthenticateAsClientAsync(options, limit.Token);
        }
        catch (Exception ex) when (ex is AuthenticationException or IOException ||
            (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return presented && !pinned
                ? Result(NeighborAnswer.OtherNode, "Neighbor.OtherCertificate", peer)
                : Result(NeighborAnswer.PortOpen, "Neighbor.NoTls", peer);
        }

        return await AnswersHealthAsync(tls, peer, timeout, cancellationToken)
            ? Result(NeighborAnswer.NodeAnswers, "Neighbor.ServiceAnswers", peer)
            : Result(NeighborAnswer.PortOpen, "Neighbor.NoService", peer);
    }

    /// <summary>
    /// Asks the service of a neighbour for its health over an open TLS connection.
    /// </summary>
    /// <param name="tls">The connection.</param>
    /// <param name="peer">The neighbour.</param>
    /// <param name="timeout">How long the answer may take.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns><see langword="true"/> when the service answered with success.</returns>
    private static async Task<bool> AnswersHealthAsync(SslStream tls, PeerDescriptor peer, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // The authority brackets an IPv6 address, which the Host header needs.
        var authority = new UriBuilder(Uri.UriSchemeHttps, peer.Host, peer.ReachablePort).Uri.Authority;
        var request = $"GET {ApiRoutes.HEALTH} HTTP/1.1\r\nHost: {authority}\r\nConnection: close\r\n\r\n";
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(timeout);
            await tls.WriteAsync(Encoding.ASCII.GetBytes(request), limit.Token);
            await tls.FlushAsync(limit.Token);
        }
        catch (Exception ex) when (ex is IOException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return false;
        }

        // "HTTP/1.1 200 OK": the code is the second word.
        var status = await ReadLineWithinAsync(tls, timeout, cancellationToken);
        var words = status?.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        return words is { Length: >= 2 } &&
            words[0].StartsWith("HTTP/", StringComparison.Ordinal) &&
            words[1] == "200";
    }

    /// <summary>
    /// Reads one line the neighbour sends, within a time limit.
    /// </summary>
    /// <param name="stream">The connection.</param>
    /// <param name="timeout">How long the line may take.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns>The line without its end, or <see langword="null"/> when none came in time.</returns>
    private static async Task<string?> ReadLineWithinAsync(Stream stream, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            return await ReadLineAsync(stream, limit.Token);
        }
        catch (Exception ex) when (ex is IOException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    /// <summary>
    /// Reads one ASCII line of at most <see cref="MAX_LINE_LENGTH"/> bytes.
    /// </summary>
    /// <param name="stream">The connection.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The line without its end, or <see langword="null"/> when the connection closed before a byte came.</returns>
    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        var line = new List<byte>();
        var buffer = new byte[1];
        while (line.Count < MAX_LINE_LENGTH)
        {
            if (await stream.ReadAsync(buffer, cancellationToken) == 0)
            {
                break;
            }

            if (buffer[0] == (byte)'\n')
            {
                break;
            }

            line.Add(buffer[0]);
        }

        if (line.Count == 0)
        {
            return null;
        }

        return Encoding.ASCII.GetString(line.ToArray()).TrimEnd('\r');
    }

    /// <summary>
    /// Checks a presented certificate against the pinned fingerprint.
    /// </summary>
    /// <param name="certificate">The certificate, or <see langword="null"/> when none was presented.</param>
    /// <param name="fingerprint">The pinned fingerprint.</param>
    /// <returns><see langword="true"/> when the certificate is the pinned one.</returns>
    private static bool IsPinned(X509Certificate? certificate, string? fingerprint)
    {
        if (certificate is null)
        {
            return false;
        }

        using var presented = new X509Certificate2(certificate);
        try
        {
            return NodeCertificateStore.Matches(presented, fingerprint);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// Creates an outcome with its message.
    /// </summary>
    /// <param name="answer">How far the check got.</param>
    /// <param name="key">The key of the message, which names the host, the port and the neighbour.</param>
    /// <param name="peer">The neighbour.</param>
    /// <returns>The outcome.</returns>
    private NeighborProbeResult Result(NeighborAnswer answer, string key, PeerDescriptor peer)
        => new(answer, _localizer.Format(key, peer.Host, peer.ReachablePort, peer.Id));
}

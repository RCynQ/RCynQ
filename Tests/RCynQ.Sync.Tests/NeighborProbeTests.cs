using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RCynQ.Core.Abstractions.Processes;
using RCynQ.Core.Config;
using RCynQ.Core.Enums;
using RCynQ.Core.Exceptions;
using RCynQ.Core.Ids;
using RCynQ.Ssh.Keys;
using RCynQ.Ssh.Keys.HostKeys;
using RCynQ.Sync.Endpoint;
using RCynQ.Sync.Reachability;

namespace RCynQ.Sync.Tests;

/// <summary>
/// Tests of the step-by-step check of a neighbour against real loopback servers: an open port is not an answer, the
/// service has to answer, and the neighbour has to show the key or certificate pinned for it.
/// </summary>
public sealed class NeighborProbeTests : IDisposable
{
    /// <summary>The blob of the host key the SSH neighbour owns.</summary>
    private const string HOST_KEY_BLOB = "AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl";

    /// <summary>The greeting of an SSH server.</summary>
    private const string SSH_BANNER = "SSH-2.0-OpenSSH_9.5\r\n";

    /// <summary>How long each step of a check may take in the tests.</summary>
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>The temporary directory of the certificate.</summary>
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rcynq-neighbor-probe-tests", Guid.NewGuid().ToString("N"));

    /// <summary>The runner of <c>ssh-keyscan</c>.</summary>
    private readonly IProcessRunner _processes = Substitute.For<IProcessRunner>();

    /// <summary>The probe under test.</summary>
    private readonly NeighborProbe _probe;

    /// <summary>
    /// Initializes a new instance of the <see cref="NeighborProbeTests"/> class.
    /// </summary>
    public NeighborProbeTests()
    {
        _probe = new NeighborProbe(TestTexts.English, new HostKeyVerifier(_processes, new SshClientOptions()));
    }

    /// <summary>Gets the fingerprint of the host key the SSH neighbour owns.</summary>
    private static string HostKeyFingerprint => new SshPublicKey("ssh-ed25519", HOST_KEY_BLOB, null).Fingerprint;

    /// <summary>
    /// Verifies that a port nobody listens on is told as no answer at all.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Closed_Port_Is_Unreachable()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var result = await _probe.ProbeAsync(SshPeer(port), _timeout);

        result.Answer.Should().Be(NeighborAnswer.Unreachable);
        result.Answers.Should().BeFalse();
        result.Message.Should().Contain($"127.0.0.1:{port}");
    }

    /// <summary>
    /// Verifies that an open port where no SSH server greets is not taken for the neighbour.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Open_Port_Without_An_Ssh_Server_Is_Only_An_Open_Port()
    {
        using var server = new LoopbackServer(async stream => await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 400 Bad Request\r\n\r\n")));

        var result = await _probe.ProbeAsync(SshPeer(server.Port), _timeout);

        result.Answer.Should().Be(NeighborAnswer.PortOpen);
        result.Message.Should().Be(TestTexts.English.Format("Neighbor.NoSsh", "127.0.0.1", server.Port, "relay-1"));
    }

    /// <summary>
    /// Verifies that an SSH server answers but is not confirmed when no host key is pinned for the neighbour, and that
    /// nothing else is run for it.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Ssh_Server_Without_A_Pinned_Key_Answers_Unconfirmed()
    {
        using var server = SshServer();

        var result = await _probe.ProbeAsync(SshPeer(server.Port), _timeout);

        result.Answer.Should().Be(NeighborAnswer.ServiceAnswers);
        result.Answers.Should().BeTrue();
        await _processes.DidNotReceiveWithAnyArgs().RunAsync(default!, default);
    }

    /// <summary>
    /// Verifies that an SSH server with the pinned host key is the neighbour, and one with another key is not.
    /// </summary>
    /// <param name="owned">The host key the server shows.</param>
    /// <param name="expected">The expected outcome.</param>
    /// <returns>A task representing the test.</returns>
    [Theory]
    [InlineData(HOST_KEY_BLOB, NeighborAnswer.NodeAnswers)]
    [InlineData("AAAAC3NzaC1lZDI1NTE5AAAAIAcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcHBwcH", NeighborAnswer.OtherNode)]
    public async Task Ssh_Server_Is_Confirmed_By_Its_Pinned_Host_Key(string owned, NeighborAnswer expected)
    {
        using var server = SshServer();
        _processes.RunAsync(Arg.Any<ProcessSpec>(), Arg.Any<CancellationToken>())
            .Returns(new ProcessResult(0, $"127.0.0.1 ssh-ed25519 {owned}\n", string.Empty));

        var result = await _probe.ProbeAsync(SshPeer(server.Port, HostKeyFingerprint), _timeout);

        result.Answer.Should().Be(expected);
    }

    /// <summary>
    /// Verifies that an SSH server whose host key cannot be read still answers, without being confirmed.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Ssh_Server_Whose_Key_Cannot_Be_Read_Answers_Unconfirmed()
    {
        using var server = SshServer();
        _processes.RunAsync(Arg.Any<ProcessSpec>(), Arg.Any<CancellationToken>()).ThrowsAsync(new SyncBridgeException("ssh-keyscan was not found"));

        var result = await _probe.ProbeAsync(SshPeer(server.Port, HostKeyFingerprint), _timeout);

        result.Answer.Should().Be(NeighborAnswer.ServiceAnswers);
        result.Message.Should().Be(TestTexts.English.Format("Neighbor.SshKeyUnread", "127.0.0.1", server.Port, "relay-1"));
    }

    /// <summary>
    /// Verifies that a neighbour without an SSH server is confirmed by its pinned certificate and the answer of its
    /// service, which is the case of an Origin a Relay forwards to.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Service_With_The_Pinned_Certificate_That_Answers_Is_The_Neighbor()
    {
        using var certificate = Certificate();
        using var server = TlsServer(certificate, "HTTP/1.1 200 OK");

        var result = await _probe.ProbeAsync(DirectPeer(server.Port, NodeCertificateStore.Fingerprint(certificate)), _timeout);

        result.Answer.Should().Be(NeighborAnswer.NodeAnswers);
        result.Message.Should().Be(TestTexts.English.Format("Neighbor.ServiceAnswers", "127.0.0.1", server.Port, "origin-1"));
        server.Request.Should().StartWith("GET /health HTTP/1.1");
    }

    /// <summary>
    /// Verifies that a TLS server with another certificate is told as another node, not as the neighbour.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Service_With_Another_Certificate_Is_Another_Node()
    {
        using var certificate = Certificate();
        using var server = TlsServer(certificate, "HTTP/1.1 200 OK");

        var result = await _probe.ProbeAsync(DirectPeer(server.Port, "SHA256:" + new string('A', 64)), _timeout);

        result.Answer.Should().Be(NeighborAnswer.OtherNode);
    }

    /// <summary>
    /// Verifies the two ways a TLS port can be open without the neighbour behind it: no TLS at all, or the certificate
    /// without a service that answers.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Open_Tls_Port_Without_The_Service_Is_Only_An_Open_Port()
    {
        using var certificate = Certificate();
        var fingerprint = NodeCertificateStore.Fingerprint(certificate);
        using var plain = new LoopbackServer(_ => Task.CompletedTask);
        using var failing = TlsServer(certificate, "HTTP/1.1 503 Service Unavailable");

        var noTls = await _probe.ProbeAsync(DirectPeer(plain.Port, fingerprint), _timeout);
        var noService = await _probe.ProbeAsync(DirectPeer(failing.Port, fingerprint), _timeout);

        noTls.Answer.Should().Be(NeighborAnswer.PortOpen);
        noTls.Message.Should().Be(TestTexts.English.Format("Neighbor.NoTls", "127.0.0.1", plain.Port, "origin-1"));
        noService.Answer.Should().Be(NeighborAnswer.PortOpen);
        noService.Message.Should().Be(TestTexts.English.Format("Neighbor.NoService", "127.0.0.1", failing.Port, "origin-1"));
    }

    /// <summary>
    /// Deletes the temporary directory.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>
    /// Describes a neighbour with an SSH server on loopback.
    /// </summary>
    /// <param name="port">Its SSH port.</param>
    /// <param name="hostKeyFingerprint">The host key pinned for it, or <see langword="null"/>.</param>
    /// <returns>The neighbour.</returns>
    private static PeerDescriptor SshPeer(int port, string? hostKeyFingerprint = null)
        => new(new NodeId("relay-1"), "Relay", NodeRole.Relay, "127.0.0.1", port, "rcynq", hostKeyFingerprint);

    /// <summary>
    /// Describes a neighbour without an SSH server, listening with TLS on loopback.
    /// </summary>
    /// <param name="port">Its TLS port.</param>
    /// <param name="tlsFingerprint">The certificate pinned for it.</param>
    /// <returns>The neighbour.</returns>
    private static PeerDescriptor DirectPeer(int port, string tlsFingerprint)
        => new(
            new NodeId("origin-1"), "Origin", NodeRole.Origin, "127.0.0.1", 22, "rcynq",
            endpointMode: EndpointMode.Direct, tlsFingerprint: tlsFingerprint, endpointPort: port);

    /// <summary>
    /// Starts a server that greets like an SSH server.
    /// </summary>
    /// <returns>The server.</returns>
    private static LoopbackServer SshServer()
        => new(async stream => await stream.WriteAsync(Encoding.ASCII.GetBytes(SSH_BANNER)));

    /// <summary>
    /// Starts a TLS server that answers every request with a status line.
    /// </summary>
    /// <param name="certificate">Its certificate.</param>
    /// <param name="statusLine">The status line of its answer.</param>
    /// <returns>The server.</returns>
    private static LoopbackServer TlsServer(X509Certificate2 certificate, string statusLine)
        => new(async (stream, server) =>
        {
            await using var tls = new SslStream(stream);
            await tls.AuthenticateAsServerAsync(certificate);
            using var reader = new StreamReader(tls, Encoding.ASCII, leaveOpen: true);
            server.Request = await reader.ReadLineAsync() ?? string.Empty;
            await tls.WriteAsync(Encoding.ASCII.GetBytes($"{statusLine}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
            await tls.FlushAsync();
        });

    /// <summary>
    /// Creates the certificate of a node, as its TLS endpoint uses it.
    /// </summary>
    /// <returns>The certificate with its key.</returns>
    private X509Certificate2 Certificate() => NodeCertificateStore.GetOrCreate(AppDataPaths.FromRoot(_root), "origin-1");

    /// <summary>
    /// A server on a free loopback port that serves one connection after another with a handler.
    /// </summary>
    private sealed class LoopbackServer : IDisposable
    {
        /// <summary>The listener.</summary>
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        /// <summary>Stops the server.</summary>
        private readonly CancellationTokenSource _stop = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="LoopbackServer"/> class.
        /// </summary>
        /// <param name="handler">Serves one connection.</param>
        public LoopbackServer(Func<NetworkStream, Task> handler)
            : this((stream, _) => handler(stream))
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="LoopbackServer"/> class.
        /// </summary>
        /// <param name="handler">Serves one connection; it may note what it received on the server.</param>
        public LoopbackServer(Func<NetworkStream, LoopbackServer, Task> handler)
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = ServeAsync(handler);
        }

        /// <summary>Gets the port the server listens on.</summary>
        public int Port { get; }

        /// <summary>Gets or sets the first line of the last request the server received.</summary>
        public string Request { get; set; } = string.Empty;

        /// <summary>
        /// Stops the server.
        /// </summary>
        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
            _stop.Dispose();
        }

        /// <summary>
        /// Accepts connections until the server stops; a connection the client gave up on is simply closed.
        /// </summary>
        /// <param name="handler">Serves one connection.</param>
        /// <returns>A task that completes when the server stops.</returns>
        private async Task ServeAsync(Func<NetworkStream, LoopbackServer, Task> handler)
        {
            var token = _stop.Token;
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(token);
                }
                catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
                {
                    return;
                }

                using (client)
                {
                    try
                    {
                        await handler(client.GetStream(), this);
                    }
                    catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException)
                    {
                        // The client refused the certificate or went away: that is what some tests check.
                    }
                }
            }
        }
    }
}

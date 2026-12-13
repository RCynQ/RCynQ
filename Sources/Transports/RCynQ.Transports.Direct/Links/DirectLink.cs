using RCynQ.Core.Abstractions.Network;
using RCynQ.Core.Config;
using RCynQ.Core.Diagnostics;
using RCynQ.Core.Enums;
using RCynQ.Core.State;
using RCynQ.Localization;
using RCynQ.Transports.Abstractions.Links;

namespace RCynQ.Transports.Direct.Links;

/// <summary>
/// A link over the existing network: nothing is started, readiness is the answer of the peer's service on its port.
/// </summary>
/// <remarks>
/// An open port is not taken for an answer: the SSH server of the peer, or its own TLS endpoint when it runs none, has
/// to answer and show the key or certificate pinned for it (see <see cref="INeighborProbe"/>).
/// </remarks>
public sealed class DirectLink : TransportLinkBase
{
    /// <summary>
    /// How long each step of a probe may take.
    /// </summary>
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Checks the peer step by step.
    /// </summary>
    private readonly INeighborProbe _probe;

    /// <summary>
    /// The localizer of the messages.
    /// </summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="DirectLink"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="config">The link configuration.</param>
    /// <param name="probe">Checks the peer step by step.</param>
    /// <param name="timeProvider">The clock.</param>
    public DirectLink(ILocalizer localizer, ChainLinkConfig config, INeighborProbe probe, TimeProvider timeProvider)
        : base(localizer, config, TransportKind.Direct, timeProvider)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
    }

    /// <inheritdoc />
    protected override Task StartCoreAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    protected override Task StopCoreAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    protected override async Task<LinkState> ProbeCoreAsync(CancellationToken cancellationToken)
    {
        var result = await _probe.ProbeAsync(Config.Peer, ProbeTimeout, cancellationToken);
        return CreateState(result.Answers ? LinkStatus.Ready : LinkStatus.Failed, result.Message);
    }

    /// <inheritdoc />
    protected override async Task<DiagnosticResult> DiagnoseCoreAsync(CancellationToken cancellationToken)
    {
        var result = await _probe.ProbeAsync(Config.Peer, ProbeTimeout, cancellationToken);
        if (result.Answers)
        {
            return DiagnosticResult.Pass(CheckName, result.Message);
        }

        var peer = Config.Peer;
        var fix = result.Answer == NeighborAnswer.OtherNode
            ? _localizer.Format("Direct.CheckIdentity", peer.Host, peer.ReachablePort, peer.Id)
            : peer.EndpointMode == EndpointMode.Direct
                ? _localizer.Format("Direct.CheckOwnPort", peer.Host, peer.EndpointPort)
                : _localizer.Format("Direct.CheckSsh", peer.Host, peer.SshPort);
        return DiagnosticResult.Fail(CheckName, result.Message, fix);
    }
}

using RCynQ.Core.Abstractions.Network;
using RCynQ.Core.Diagnostics;
using RCynQ.Core.Enums;
using RCynQ.Localization;

namespace RCynQ.Sync.Diagnostics.Checks;

/// <summary>
/// Checks that the direct neighbours answer: the first chain link on Workstation and Origin, every link on a Relay.
/// </summary>
/// <remarks>
/// A neighbour answers when the service it should run on its port does (see <see cref="INeighborProbe"/>), not when
/// the port is merely open. Whether the neighbour still counts this node among its own is not something it tells.
/// </remarks>
public sealed class NeighborReachabilityCheck : DiagnosticCheckBase
{
    /// <summary>How long each step of a check of a neighbour may take.</summary>
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    /// <summary>Checks a neighbour step by step.</summary>
    private readonly INeighborProbe _probe;

    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="NeighborReachabilityCheck"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="probe">Checks a neighbour step by step.</param>
    public NeighborReachabilityCheck(ILocalizer localizer, INeighborProbe probe)
        : base("NeighborReachability", _allRoles)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
    }

    /// <inheritdoc />
    public override async Task<DiagnosticResult> RunAsync(DiagnosticContext context, CancellationToken cancellationToken = default)
    {
        if (context.Chain.Count == 0)
        {
            return Fail(_localizer.Get("Diag.Chain.None"), _localizer.Get("Diag.Neighbours.AddLinks"));
        }

        var neighbours = context.Node.Role == NodeRole.Relay ? context.Chain : context.Chain.Take(1).ToArray();
        var answering = new List<string>();
        var silent = new List<string>();
        foreach (var link in neighbours)
        {
            var result = await _probe.ProbeAsync(link.Peer, _timeout, cancellationToken);
            (result.Answers ? answering : silent).Add(_localizer.Format("Diag.Neighbours.Item", link.Name, result.Message));
        }

        return silent.Count == 0
            ? Pass(_localizer.Format("Diag.Neighbours.Ok", string.Join(" ", answering)))
            : Fail(_localizer.Format("Diag.Neighbours.Unreachable", string.Join(" ", silent)), _localizer.Get("Diag.Neighbours.Fix"));
    }
}

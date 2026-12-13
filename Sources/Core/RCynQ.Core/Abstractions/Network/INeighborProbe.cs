using RCynQ.Core.Config;

namespace RCynQ.Core.Abstractions.Network;

/// <summary>
/// Checks a neighbour step by step and tells how far the check got: an open port, the service the neighbour should
/// run there, and the neighbour itself by the key or certificate pinned for it.
/// </summary>
/// <remarks>
/// An open port alone says little: any program may listen there. The check therefore goes on to what only the
/// neighbour can show. It cannot tell whether the neighbour still counts this node among its own: nothing a neighbour
/// answers without authentication says that.
/// </remarks>
public interface INeighborProbe
{
    /// <summary>
    /// Checks a neighbour.
    /// </summary>
    /// <param name="peer">The neighbour.</param>
    /// <param name="timeout">How long each step may take.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns>The outcome; a neighbour that does not answer is an outcome, not an exception.</returns>
    Task<NeighborProbeResult> ProbeAsync(PeerDescriptor peer, TimeSpan timeout, CancellationToken cancellationToken = default);
}

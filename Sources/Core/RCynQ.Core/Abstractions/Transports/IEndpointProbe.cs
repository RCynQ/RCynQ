using RCynQ.Core.Config;
using RCynQ.Core.State;

namespace RCynQ.Core.Abstractions.Transports;

/// <summary>
/// Tells the state of the link to the counterpart endpoint of a chain the way a patch travels: through the relays.
/// </summary>
/// <remarks>
/// A transport link checks whether its peer answers on the network when asked directly. That is true for a neighbour
/// and wrong for the counterpart endpoint behind a relay, which cannot be reached directly by design: such a check
/// reports "no connection" for a node that exchanges patches without trouble. The state of that link comes from here
/// instead. So does the state of a relay the counterpart endpoint has just answered through: the answer proves the
/// relay passes traffic, even when a probe of its own port gave up a moment ago.
/// </remarks>
public interface IEndpointProbe
{
    /// <summary>
    /// Gets the state of a link when it leads to the counterpart endpoint of the chain, or to a relay the counterpart
    /// has just answered through.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="chain">All links of the node.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// The state, or <see langword="null"/> when the link leads to neither and its transport is the one to ask.
    /// </returns>
    Task<LinkState?> GetStateAsync(ChainLinkConfig link, IReadOnlyList<ChainLinkConfig> chain, CancellationToken cancellationToken = default);
}

namespace RCynQ.Cli.Services;

/// <summary>
/// Tells whether the service of a node runs on this computer.
/// </summary>
public interface ILocalServiceProbe
{
    /// <summary>
    /// Asks the loopback port of the local service whether the service of a node answers there.
    /// </summary>
    /// <param name="port">The port of the local API of the node.</param>
    /// <param name="nodeId">The identifier of the node; the service of another Workstation profile on the same port does
    /// not count.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns><see langword="true"/> when the service of this node, or a service that does not name its node, answers.</returns>
    Task<bool> IsRunningAsync(int port, string nodeId, CancellationToken cancellationToken);
}

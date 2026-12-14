using CliFx.Exceptions;

namespace RCynQ.Cli.Hosting;

/// <summary>
/// Creates the node context of a command.
/// </summary>
public interface INodeContextFactory
{
    /// <summary>
    /// Loads and validates the configuration and builds the node services.
    /// </summary>
    /// <param name="configPath">The explicit configuration path, or <see langword="null"/> for the default.</param>
    /// <param name="profile">The name or identifier of a Workstation profile, or <see langword="null"/> for the active one.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The node context.</returns>
    /// <exception cref="CommandException">The configuration is missing or invalid.</exception>
    Task<NodeContext> CreateAsync(string? configPath, string? profile, CancellationToken cancellationToken);

    /// <summary>
    /// Opens the services of a node only to read its data: no migration, no record of the node or its links is written.
    /// Used for the node of another Workstation profile, whose service may hold its database right now.
    /// </summary>
    /// <param name="configPath">The configuration of the node.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The node context.</returns>
    /// <exception cref="CommandException">The configuration is missing or invalid.</exception>
    Task<NodeContext> OpenReadOnlyAsync(string configPath, CancellationToken cancellationToken);
}

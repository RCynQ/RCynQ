using RCynQ.Core.Config.Profiles;

namespace RCynQ.Cli.Services;

/// <summary>
/// Finds the configuration a command works with: the file given with <c>--config</c>, or the configuration of a
/// Workstation profile.
/// </summary>
public interface IConfigPathResolver
{
    /// <summary>
    /// Gets the Workstation profiles, or <see langword="null"/> when the configuration is chosen explicitly
    /// (<c>RCYNQ_CONFIG</c>, <c>./syncbridge.json</c>) and there are no profiles.
    /// </summary>
    IProfileCatalog? Catalog { get; }

    /// <summary>
    /// Resolves the configuration file of a command.
    /// </summary>
    /// <param name="explicitPath">The value of <c>--config</c>, or <see langword="null"/>; it wins over the profiles.</param>
    /// <param name="profile">The value of <c>--profile</c>, or <see langword="null"/> for the active profile.</param>
    /// <returns>The full path of the configuration file.</returns>
    /// <exception cref="RCynQ.Core.Exceptions.SyncBridgeException">There is no profile of that name.</exception>
    string Resolve(string? explicitPath, string? profile);
}

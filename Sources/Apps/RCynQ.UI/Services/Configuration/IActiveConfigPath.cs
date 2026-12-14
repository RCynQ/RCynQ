namespace RCynQ.UI.Services.Configuration;

/// <summary>
/// The configuration file the application works with now: the one of the active Workstation profile, which a switch of
/// the profile changes while the application runs.
/// </summary>
public interface IActiveConfigPath
{
    /// <summary>
    /// Gets the full path of the configuration file.
    /// </summary>
    string ConfigPath { get; }

    /// <summary>
    /// Raised after <see cref="ConfigPath"/> changed.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Makes another configuration file the active one, as the switch of a profile does; the same file again changes
    /// nothing.
    /// </summary>
    /// <param name="configPath">The configuration file.</param>
    void Set(string configPath);
}

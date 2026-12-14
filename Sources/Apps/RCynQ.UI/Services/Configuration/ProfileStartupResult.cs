using RCynQ.Core.Config.Profiles;

namespace RCynQ.UI.Services.Configuration;

/// <summary>
/// What the application starts with: the configuration, the Workstation profiles and the settings file.
/// </summary>
/// <param name="ConfigPath">The configuration file of the node to start.</param>
/// <param name="Catalog">The profiles, or <see langword="null"/> when the configuration was given explicitly.</param>
/// <param name="State">The profiles after loading, or <see langword="null"/> without profiles.</param>
/// <param name="UiSettingsPath">The settings file of the application.</param>
public sealed record ProfileStartupResult(string ConfigPath, IProfileCatalog? Catalog, ProfileCatalogState? State, string UiSettingsPath);

using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Localization;

namespace RCynQ.UI.Services.Configuration;

/// <summary>
/// Decides which configuration the application starts with: the one given on the command line, or the active
/// Workstation profile.
/// </summary>
public static class ProfileStartup
{
    /// <summary>
    /// The option that names the configuration file.
    /// </summary>
    private const string CONFIG_OPTION = "--config";

    /// <summary>
    /// Finds where the profiles of this installation live.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The layout, or <see langword="null"/> when the configuration is chosen explicitly and there are no profiles.</returns>
    public static ProfileLayout? ResolveLayout(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return ConfigLocations.ResolveProfileLayout(Argument(args));
    }

    /// <summary>
    /// Brings the profiles to a usable state and picks the configuration to start with.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="layout">Where the profiles live, from <see cref="ResolveLayout"/>; <see langword="null"/> without profiles.</param>
    /// <param name="localizer">Names the default profile; its language is already chosen.</param>
    /// <param name="timeProvider">Dates a profile made now.</param>
    /// <returns>What to start with.</returns>
    public static ProfileStartupResult Resolve(IReadOnlyList<string> args, ProfileLayout? layout, ILocalizer localizer, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (layout is null)
        {
            var configPath = ConfigLocations.Resolve(Argument(args));
            return new ProfileStartupResult(configPath, null, null, JsonUiSettingsStore.PathFor(configPath));
        }

        var catalog = new ProfileCatalog(layout, timeProvider);
        var state = catalog.Load(localizer.Get("Profile.DefaultName"));
        return new ProfileStartupResult(state.Active.ConfigPath, catalog, state, layout.SettingsPath);
    }

    /// <summary>
    /// Reads the value of <c>--config</c>.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The value, or <see langword="null"/>.</returns>
    private static string? Argument(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (args[i] == CONFIG_OPTION)
            {
                return args[i + 1];
            }
        }

        return null;
    }
}

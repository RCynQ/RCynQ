using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Localization;
using RCynQ.Sync.Configuration;

namespace RCynQ.Cli.Services;

/// <summary>
/// <see cref="IConfigPathResolver"/> over the profiles of this installation.
/// </summary>
public sealed class ConfigPathResolver : IConfigPathResolver
{
    /// <summary>Names the default profile when the profiles have to be made.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigPathResolver"/> class.
    /// </summary>
    /// <param name="localizer">Names the default profile when the profiles have to be made.</param>
    /// <param name="catalog">The profiles, or <see langword="null"/> when there are none.</param>
    public ConfigPathResolver(ILocalizer localizer, IProfileCatalog? catalog)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        Catalog = catalog;
    }

    /// <inheritdoc />
    public IProfileCatalog? Catalog { get; }

    /// <summary>
    /// Creates the resolver of this process: the profiles where <see cref="ConfigLocations.ResolveProfileLayout"/> finds
    /// them.
    /// </summary>
    /// <param name="localizer">Names the default profile when the profiles have to be made.</param>
    /// <returns>The resolver.</returns>
    public static ConfigPathResolver CreateDefault(ILocalizer localizer)
    {
        var layout = ConfigLocations.ResolveProfileLayout(null);
        return new ConfigPathResolver(localizer, layout is null ? null : new ProfileCatalog(layout, TimeProvider.System));
    }

    /// <inheritdoc />
    public string Resolve(string? explicitPath, string? profile)
    {
        return ConfigurationFileEditor.ResolvePath(explicitPath, Catalog, profile, _localizer);
    }
}

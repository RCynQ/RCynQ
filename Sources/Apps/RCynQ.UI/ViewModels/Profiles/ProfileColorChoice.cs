using Avalonia.Media;
using Avalonia.Media.Immutable;
using RCynQ.Core.Enums;
using RCynQ.Localization;
using RCynQ.UI.Services.Profiles;

namespace RCynQ.UI.ViewModels.Profiles;

/// <summary>
/// One colour of the palette a profile can take, as the edit window offers it.
/// </summary>
public sealed class ProfileColorChoice
{
    /// <summary>How far the glow of the chosen swatch spreads, in pixels.</summary>
    private const double GLOW_RADIUS = 14;

    /// <summary>How strong the glow of the chosen swatch is.</summary>
    private const double GLOW_OPACITY = 1;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileColorChoice"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the name of the colour.</param>
    /// <param name="color">The colour.</param>
    public ProfileColorChoice(ILocalizer localizer, ProfileColor color)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        Color = color;
        var shade = ProfilePalette.Color(color);
        Brush = new ImmutableSolidColorBrush(shade);
        Glow = new ImmutableDropShadowEffect(0, 0, GLOW_RADIUS, shade, GLOW_OPACITY);
        Name = localizer.Get($"Profile.Color.{color}");
    }

    /// <summary>Gets the colour.</summary>
    public ProfileColor Color { get; }

    /// <summary>Gets the brush the swatch is painted with.</summary>
    public IBrush Brush { get; }

    /// <summary>Gets the glow in this colour around the ring of the chosen swatch.</summary>
    public IEffect Glow { get; }

    /// <summary>Gets the name of the colour, read out for the swatch.</summary>
    public string Name { get; }
}

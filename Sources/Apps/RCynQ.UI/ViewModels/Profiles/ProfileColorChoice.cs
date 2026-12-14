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
    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileColorChoice"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the name of the colour.</param>
    /// <param name="color">The colour.</param>
    public ProfileColorChoice(ILocalizer localizer, ProfileColor color)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        Color = color;
        Brush = new ImmutableSolidColorBrush(ProfilePalette.Color(color));
        Name = localizer.Get($"Profile.Color.{color}");
    }

    /// <summary>Gets the colour.</summary>
    public ProfileColor Color { get; }

    /// <summary>Gets the brush the swatch is painted with.</summary>
    public IBrush Brush { get; }

    /// <summary>Gets the name of the colour, read out for the swatch.</summary>
    public string Name { get; }
}

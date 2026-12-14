using Avalonia;
using Avalonia.Media;
using RCynQ.Core.Enums;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// The accent of the window in the colour of the Workstation profile: the underline of the selected tab and the line
/// that runs while the profile switches.
/// </summary>
public static class ProfileAccent
{
    /// <summary>
    /// The key of the brush the accented elements take as a dynamic resource.
    /// </summary>
    public const string RESOURCE_KEY = "ProfileAccentBrush";

    /// <summary>
    /// Paints the accent of an element and everything in it in the colour of a profile.
    /// </summary>
    /// <param name="host">The element, usually the window.</param>
    /// <param name="color">The colour of the profile, or <see langword="null"/> for the accent of the theme.</param>
    public static void Apply(StyledElement host, ProfileColor? color)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (color is { } value)
        {
            host.Resources[RESOURCE_KEY] = new SolidColorBrush(ProfilePalette.Color(value));
        }
        else
        {
            host.Resources.Remove(RESOURCE_KEY);
        }
    }
}

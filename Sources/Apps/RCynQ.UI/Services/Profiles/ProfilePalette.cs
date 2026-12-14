using Avalonia.Media;
using RCynQ.Core.Enums;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// The shades of the colours of the Workstation profiles, chosen to read well on the dark theme.
/// </summary>
public static class ProfilePalette
{
    /// <summary>
    /// Gets the shade of a profile colour.
    /// </summary>
    /// <param name="color">The colour of the profile.</param>
    /// <returns>The shade; an unknown value gets the gray one.</returns>
    public static Color Color(ProfileColor color) => color switch
    {
        ProfileColor.Blue => Avalonia.Media.Color.FromRgb(0x4A, 0x8F, 0xF7),
        ProfileColor.Green => Avalonia.Media.Color.FromRgb(0x3F, 0xB9, 0x50),
        ProfileColor.Amber => Avalonia.Media.Color.FromRgb(0xD2, 0x99, 0x22),
        ProfileColor.Red => Avalonia.Media.Color.FromRgb(0xF8, 0x51, 0x49),
        ProfileColor.Purple => Avalonia.Media.Color.FromRgb(0xA3, 0x71, 0xF7),
        ProfileColor.Teal => Avalonia.Media.Color.FromRgb(0x39, 0xC5, 0xCF),
        ProfileColor.Pink => Avalonia.Media.Color.FromRgb(0xDB, 0x61, 0xA2),
        _ => Avalonia.Media.Color.FromRgb(0x8B, 0x94, 0x9E),
    };
}

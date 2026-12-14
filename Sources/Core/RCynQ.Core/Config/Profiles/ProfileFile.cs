using RCynQ.Core.Enums;

namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// The contents of <c>profile.json</c>: what describes a profile apart from its node configuration.
/// </summary>
internal sealed class ProfileFile
{
    /// <summary>
    /// Gets or sets the name of the profile.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the colour of the profile.
    /// </summary>
    public ProfileColor Color { get; set; } = ProfileColor.Gray;

    /// <summary>
    /// Gets or sets when the profile was made.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}

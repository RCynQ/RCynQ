using RCynQ.Core.Enums;

namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// A Workstation profile: one "job" on this computer with its own node configuration and data.
/// </summary>
/// <param name="Id">The stable identifier, the name of the profile folder; never changes, unlike the name.</param>
/// <param name="Name">The name the user gave the profile.</param>
/// <param name="Color">The colour of the profile.</param>
/// <param name="CreatedAt">When the profile was made; the cards are shown in this order.</param>
/// <param name="Directory">The full path of the profile folder.</param>
public sealed record ProfileInfo(string Id, string Name, ProfileColor Color, DateTimeOffset CreatedAt, string Directory)
{
    /// <summary>
    /// Gets the full path of the node configuration of the profile.
    /// </summary>
    public string ConfigPath => Path.Combine(Directory, SyncBridgeOptions.DEFAULT_FILE_NAME);
}

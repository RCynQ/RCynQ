namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// Where the Workstation profiles of this installation live.
/// </summary>
/// <param name="ConfigRoot">The configuration folder: it holds <c>profiles/</c> and the settings of the application.</param>
/// <param name="DataBase">The folder the data folders of new profiles are made in, below <c>profiles/</c>.</param>
/// <param name="IsPortable">Whether this is a portable installation: the data path of a profile is then written relative
/// to its folder, so the installation can move.</param>
public sealed record ProfileLayout(string ConfigRoot, string DataBase, bool IsPortable)
{
    /// <summary>
    /// The name of the settings file of the application (language, window, active profile) in <see cref="ConfigRoot"/>.
    /// </summary>
    public const string SETTINGS_FILE_NAME = "ui-settings.json";

    /// <summary>
    /// The name of the folder of the profiles, in <see cref="ConfigRoot"/> and in <see cref="DataBase"/>.
    /// </summary>
    public const string PROFILES_DIRECTORY_NAME = "profiles";

    /// <summary>
    /// Gets the folder that holds one folder per profile.
    /// </summary>
    public string ProfilesDirectory => Path.Combine(ConfigRoot, PROFILES_DIRECTORY_NAME);

    /// <summary>
    /// Gets the settings file of the application.
    /// </summary>
    public string SettingsPath => Path.Combine(ConfigRoot, SETTINGS_FILE_NAME);

    /// <summary>
    /// Gets the node configuration of a version without profiles, moved into the first profile on update.
    /// </summary>
    public string LegacyConfigPath => Path.Combine(ConfigRoot, SyncBridgeOptions.DEFAULT_FILE_NAME);

    /// <summary>
    /// The name of the file in <see cref="ConfigRoot"/> that an RCynQ process holds while it brings the profiles to a
    /// usable state, so two processes starting together do not both do it.
    /// </summary>
    public const string LOCK_FILE_NAME = "profiles.lock";

    /// <summary>
    /// Gets the file an RCynQ process holds while it brings the profiles to a usable state.
    /// </summary>
    public string LockPath => Path.Combine(ConfigRoot, LOCK_FILE_NAME);

    /// <summary>
    /// Gets the data folder of a new profile.
    /// </summary>
    /// <param name="id">The identifier of the profile.</param>
    /// <returns>The full path.</returns>
    public string DataDirectoryOf(string id) => Path.Combine(DataBase, PROFILES_DIRECTORY_NAME, id);
}

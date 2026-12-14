using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RCynQ.Core.Config.Legacy;
using RCynQ.Core.Enums;
using RCynQ.Core.IO;
using RCynQ.Localization;

namespace RCynQ.Core.Config.Profiles;

/// <summary>
/// <see cref="IProfileCatalog"/> over the folders of <see cref="ProfileLayout.ProfilesDirectory"/>: one folder per
/// profile with <c>profile.json</c> and <c>syncbridge.json</c>. There is no list file: the folders are the list.
/// </summary>
public sealed partial class ProfileCatalog : IProfileCatalog
{
    /// <summary>
    /// The name of the description file in a profile folder.
    /// </summary>
    public const string PROFILE_FILE_NAME = "profile.json";

    /// <summary>
    /// The key of the active profile in the settings file of the application.
    /// </summary>
    public const string ACTIVE_PROFILE_KEY = "ActiveProfile";

    /// <summary>
    /// How many identifiers are tried when a new one is already taken by a folder.
    /// </summary>
    private const int MAX_ID_ATTEMPTS = 16;

    /// <summary>
    /// How many times the profiles are tried while another process holds them: about ten seconds in all.
    /// </summary>
    private const int MAX_LOCK_ATTEMPTS = 100;

    /// <summary>
    /// How long to wait between two attempts to take the profiles from another process.
    /// </summary>
    private static readonly TimeSpan _lockRetryDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// The options of the files the catalog reads and writes.
    /// </summary>
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    /// <summary>
    /// The reading options of the settings file: comments and trailing commas are allowed.
    /// </summary>
    private static readonly JsonDocumentOptions _documentOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>
    /// Serializes the changes this process makes.
    /// </summary>
    private readonly object _gate = new();

    /// <summary>
    /// The clock that dates new profiles.
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Makes the identifier of a new profile.
    /// </summary>
    private readonly Func<string> _newId;

    /// <summary>
    /// Waits before the next attempt to take the profiles from another process.
    /// </summary>
    private readonly Action<TimeSpan> _wait;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileCatalog"/> class.
    /// </summary>
    /// <param name="layout">Where the profiles live.</param>
    /// <param name="timeProvider">The clock that dates new profiles.</param>
    /// <param name="newId">Makes identifiers of new profiles; <see langword="null"/> takes 8 hexadecimal digits of a new GUID.</param>
    /// <param name="wait">Waits before the next attempt to take the profiles from another process; <see langword="null"/>
    /// waits on <paramref name="timeProvider"/>.</param>
    public ProfileCatalog(ProfileLayout layout, TimeProvider timeProvider, Func<string>? newId = null, Action<TimeSpan>? wait = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Layout = layout;
        _timeProvider = timeProvider;
        _newId = newId ?? (() => Guid.NewGuid().ToString("N")[..8]);
        _wait = wait ?? (delay => Task.Delay(delay, timeProvider).GetAwaiter().GetResult());
    }

    /// <inheritdoc />
    public ProfileLayout Layout { get; }

    /// <inheritdoc />
    public string? ActiveId
    {
        get
        {
            var value = ReadSettings()[ACTIVE_PROFILE_KEY];
            return value is JsonValue text && text.TryGetValue<string>(out var id) && IsValidId(id) ? id : null;
        }
    }

    /// <summary>
    /// Tells whether a text can be the identifier of a profile: 1 to 32 lowercase Latin letters and digits.
    /// </summary>
    /// <param name="id">The text.</param>
    /// <returns><see langword="true"/> for a valid identifier.</returns>
    public static bool IsValidId(string? id) => id is not null && IdPattern().IsMatch(id);

    /// <inheritdoc />
    public ProfileCatalogState Load(string defaultName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultName);

        lock (_gate)
        {
            // Another RCynQ process may be making the first profile right now: the list is read only after it is done.
            using var held = HoldProfiles();

            var profiles = List();
            if (profiles.Count == 0)
            {
                var migrated = File.Exists(Layout.LegacyConfigPath);
                var made = migrated ? MigrateLegacy(defaultName) : Create(defaultName, ProfileColor.Blue);
                SetActive(made.Id);
                return new ProfileCatalogState([made], made, migrated ? ProfileLoadNotice.Migrated : ProfileLoadNotice.CreatedDefault);
            }

            var storedId = ActiveId;
            var active = profiles.FirstOrDefault(profile => profile.Id == storedId);
            if (active is not null)
            {
                return new ProfileCatalogState(profiles, active, ProfileLoadNotice.None);
            }

            var first = profiles[0];
            SetActive(first.Id);
            return new ProfileCatalogState(profiles, first, storedId is null ? ProfileLoadNotice.None : ProfileLoadNotice.ActiveMissing);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ProfileInfo> List()
    {
        if (!Directory.Exists(Layout.ProfilesDirectory))
        {
            return [];
        }

        var profiles = new List<ProfileInfo>();
        foreach (var directory in Directory.EnumerateDirectories(Layout.ProfilesDirectory))
        {
            var profile = Read(Path.GetFullPath(directory));
            if (profile is not null)
            {
                profiles.Add(profile);
            }
        }

        return profiles
            .OrderBy(profile => profile.CreatedAt)
            .ThenBy(profile => profile.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <inheritdoc />
    public ProfileInfo Create(string name, ProfileColor color)
    {
        lock (_gate)
        {
            var trimmed = CheckName(name, List().Select(profile => profile.Name));
            var id = NewFreeId();
            var directory = Path.Combine(Path.GetFullPath(Layout.ProfilesDirectory), id);

            try
            {
                Directory.CreateDirectory(directory);
                var profile = new ProfileInfo(id, trimmed, color, _timeProvider.GetUtcNow(), directory);
                WriteProfileFile(profile);
                WriteMinimalConfig(profile);
                return profile;
            }
            catch
            {
                DirectoryRemoval.TryDelete(directory);
                throw;
            }
        }
    }

    /// <inheritdoc />
    public ProfileInfo Update(string id, string name, ProfileColor color)
    {
        lock (_gate)
        {
            var profiles = List();
            var current = profiles.FirstOrDefault(profile => profile.Id == id) ??
                throw LocalizedError.Argument(nameof(id), "Profile.NotFound", id);
            var trimmed = CheckName(name, profiles.Where(profile => profile.Id != id).Select(profile => profile.Name));

            var updated = current with { Name = trimmed, Color = color };
            WriteProfileFile(updated);
            return updated;
        }
    }

    /// <inheritdoc />
    public void SetActive(string id)
    {
        if (!IsValidId(id))
        {
            throw LocalizedError.Argument(nameof(id), "Profile.NotFound", id);
        }

        lock (_gate)
        {
            var settings = ReadSettings();
            settings[ACTIVE_PROFILE_KEY] = id;
            AtomicFile.WriteAllText(Layout.SettingsPath, settings.ToJsonString(_json));
        }
    }

    /// <inheritdoc />
    public void Remove(string id)
    {
        if (!IsValidId(id))
        {
            throw LocalizedError.Argument(nameof(id), "Profile.NotFound", id);
        }

        lock (_gate)
        {
            if (string.Equals(ActiveId, id, StringComparison.Ordinal))
            {
                throw LocalizedError.Create(message => new InvalidOperationException(message), "Profile.DeleteBlockedActive");
            }

            DirectoryRemoval.Delete(Path.Combine(Path.GetFullPath(Layout.ProfilesDirectory), id));
        }
    }

    /// <summary>
    /// Takes the profiles from the other RCynQ processes of this user, waiting while one of them holds them.
    /// </summary>
    /// <returns>The held lock file, or <see langword="null"/> when it cannot be made at all (a configuration folder that
    /// cannot be written): the profiles are then read without it, as nothing can be made there anyway.</returns>
    /// <exception cref="IOException">Another process held the profiles for the whole wait.</exception>
    private FileStream? HoldProfiles()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.CreateDirectory(Layout.ConfigRoot);
                return new FileStream(Layout.LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.None);
            }
            catch (IOException ex) when (FileLockErrors.IsHeldByAnotherProcess(ex))
            {
                if (attempt >= MAX_LOCK_ATTEMPTS)
                {
                    throw LocalizedError.Create(message => new IOException(message, ex), "Profile.Busy");
                }

                _wait(_lockRetryDelay);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// The pattern of a profile identifier.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex("^[a-z0-9]{1,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    /// <summary>
    /// Checks a name and trims it.
    /// </summary>
    /// <param name="name">The name as typed.</param>
    /// <param name="takenNames">The names of the other profiles.</param>
    /// <returns>The trimmed name.</returns>
    /// <exception cref="ArgumentException">The name is refused.</exception>
    private static string CheckName(string? name, IEnumerable<string> takenNames)
    {
        var error = ProfileNames.Validate(name, takenNames);
        if (error is not null)
        {
            throw LocalizedError.Argument(nameof(name), error);
        }

        return name!.Trim();
    }

    /// <summary>
    /// Moves the configuration of a version without profiles into a new profile. The profile gets the data folder the
    /// node used so far, written explicitly, so nothing moves on disk. The old file is kept as a backup in the
    /// configuration folder, next to a backup an earlier conversion left; a failure on the way leaves the old file in
    /// place and no profile behind.
    /// </summary>
    /// <param name="name">The name of the profile.</param>
    /// <returns>The new profile.</returns>
    private ProfileInfo MigrateLegacy(string name)
    {
        var legacy = Layout.LegacyConfigPath;
        var text = File.ReadAllText(legacy);
        var id = NewFreeId();
        var directory = Path.Combine(Path.GetFullPath(Layout.ProfilesDirectory), id);
        var profile = new ProfileInfo(id, name.Trim(), ProfileColor.Blue, _timeProvider.GetUtcNow(), directory);

        try
        {
            Directory.CreateDirectory(directory);
            WriteProfileFile(profile);
            AtomicFile.WriteAllText(profile.ConfigPath, ForProfile(text, profile));
            File.Copy(legacy, FreeBackupPath(legacy));
            File.Delete(legacy);
            return profile;
        }
        catch
        {
            DirectoryRemoval.TryDelete(directory);
            throw;
        }
    }

    /// <summary>
    /// Gets a name for the backup of a file that no file has yet: <c>&lt;file&gt;.bak</c>, else <c>&lt;file&gt;.1.bak</c> and
    /// so on.
    /// </summary>
    /// <param name="file">The file to back up.</param>
    /// <returns>The path of the backup.</returns>
    private static string FreeBackupPath(string file)
    {
        var path = file + ConfigurationFileMigrator.BACKUP_SUFFIX;
        for (var number = 1; File.Exists(path); number++)
        {
            path = file + "." + number.ToString(CultureInfo.InvariantCulture) + ConfigurationFileMigrator.BACKUP_SUFFIX;
        }

        return path;
    }

    /// <summary>
    /// Rewrites the old configuration for the profile folder: the data folder it resolved to is written into it, and
    /// its relative paths are rewritten to name the same files from the profile folder, as the service runs in the folder
    /// of its configuration. A rewritten path is relative to the profile folder when the installation is portable. A file
    /// that cannot be parsed is moved as it is: without <c>DataRoot</c> it resolves to the same data folder anyway, and
    /// the regular loading reports what is wrong with it.
    /// </summary>
    /// <param name="text">The old configuration.</param>
    /// <param name="profile">The new profile.</param>
    /// <returns>The configuration of the profile.</returns>
    private string ForProfile(string text, ProfileInfo profile)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(text, documentOptions: _documentOptions) as JsonObject;
        }
        catch (JsonException)
        {
            return text;
        }

        if (root is null)
        {
            return text;
        }

        var sectionKey = KeyOf(root, SyncBridgeOptions.SECTION_NAME);
        if (sectionKey is null || root[sectionKey] is not JsonObject section)
        {
            section = new JsonObject();
            root[SyncBridgeOptions.SECTION_NAME] = section;
        }

        var options = new SyncBridgeOptions
        {
            NodeId = TextOf(section, nameof(SyncBridgeOptions.NodeId)) ?? string.Empty,
            DataRoot = TextOf(section, nameof(SyncBridgeOptions.DataRoot))
        };
        var portableRoot = Layout.IsPortable ? Path.GetDirectoryName(Path.GetFullPath(Layout.ConfigRoot)) : null;
        var dataRoot = ConfigLocations.ResolveDataRoot(options, Layout.LegacyConfigPath, portableRoot);

        var dataKey = KeyOf(section, nameof(SyncBridgeOptions.DataRoot));
        if (dataKey is not null)
        {
            section.Remove(dataKey);
        }

        section[nameof(SyncBridgeOptions.DataRoot)] = Written(dataRoot, profile.Directory);
        RebasePaths(section, profile.Directory);
        return root.ToJsonString(_json);
    }

    /// <summary>
    /// Rewrites the relative paths of a configuration section moved from the configuration folder into a profile folder:
    /// the folders of the repositories and the files and programs of SSH.
    /// </summary>
    /// <param name="section">The section.</param>
    /// <param name="profileDirectory">The profile folder.</param>
    private void RebasePaths(JsonObject section, string profileDirectory)
    {
        if (KeyOf(section, nameof(SyncBridgeOptions.Repositories)) is { } repositoriesKey && section[repositoriesKey] is JsonArray repositories)
        {
            foreach (var repository in repositories.OfType<JsonObject>())
            {
                Rebase(repository, nameof(RepositoryOptions.Path), profileDirectory, isProgram: false);
            }
        }

        if (KeyOf(section, nameof(SyncBridgeOptions.Ssh)) is not { } sshKey || section[sshKey] is not JsonObject ssh)
        {
            return;
        }

        foreach (var name in new[] { nameof(SshClientOptions.IdentityFile), nameof(SshClientOptions.AuthorizedKeysPath), nameof(SshClientOptions.KnownHostsFile), nameof(SshClientOptions.ConfigFile) })
        {
            Rebase(ssh, name, profileDirectory, isProgram: false);
        }

        foreach (var name in new[] { nameof(SshClientOptions.SshExecutable), nameof(SshClientOptions.SshKeygenExecutable), nameof(SshClientOptions.SshKeyscanExecutable) })
        {
            Rebase(ssh, name, profileDirectory, isProgram: true);
        }
    }

    /// <summary>
    /// Rewrites one relative path so it names the same file from the profile folder. An absolute path, a path from the
    /// home folder (<c>~</c>) and a program name without a folder, which is looked up on the <c>PATH</c>, stay.
    /// </summary>
    /// <param name="owner">The object that holds the path.</param>
    /// <param name="name">The name of the property, matched without regard to case.</param>
    /// <param name="profileDirectory">The profile folder.</param>
    /// <param name="isProgram">Whether the value names a program.</param>
    private void Rebase(JsonObject owner, string name, string profileDirectory, bool isProgram)
    {
        var key = KeyOf(owner, name);
        if (key is null || owner[key] is not JsonValue value || !value.TryGetValue<string>(out var path) || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var trimmed = path.Trim();
        if (Path.IsPathRooted(trimmed) || trimmed.StartsWith('~') || (isProgram && string.Equals(Path.GetFileName(trimmed), trimmed, StringComparison.Ordinal)))
        {
            return;
        }

        var legacyDirectory = Path.GetDirectoryName(Path.GetFullPath(Layout.LegacyConfigPath))!;
        owner[key] = Written(Path.GetFullPath(trimmed, legacyDirectory), profileDirectory);
    }

    /// <summary>
    /// Gets a path as a profile configuration holds it: relative to the profile folder with <c>/</c> in a portable
    /// installation, so the installation can move, the full path otherwise.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <param name="profileDirectory">The profile folder.</param>
    /// <returns>The path to write.</returns>
    private string Written(string fullPath, string profileDirectory)
        => Layout.IsPortable
            ? Path.GetRelativePath(profileDirectory, fullPath).Replace('\\', '/')
            : fullPath;

    /// <summary>
    /// Finds the name of a property of a configuration object without regard to case, as the configuration binds it.
    /// </summary>
    /// <param name="owner">The object.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>The name as written in the object, or <see langword="null"/> when it has no such property.</returns>
    private static string? KeyOf(JsonObject owner, string name)
        => owner.Select(pair => pair.Key).FirstOrDefault(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Reads a non-blank string property of a configuration section, matching its name without regard to case.
    /// </summary>
    /// <param name="section">The section.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The trimmed text, or <see langword="null"/>.</returns>
    private static string? TextOf(JsonObject section, string name)
    {
        var node = section.FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
        return node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;
    }

    /// <summary>
    /// Reads one profile folder.
    /// </summary>
    /// <param name="directory">The full path of the folder.</param>
    /// <returns>The profile, or <see langword="null"/> when the folder is not a profile.</returns>
    private ProfileInfo? Read(string directory)
    {
        var id = Path.GetFileName(directory);
        var profileFile = Path.Combine(directory, PROFILE_FILE_NAME);
        var hasConfig = File.Exists(Path.Combine(directory, SyncBridgeOptions.DEFAULT_FILE_NAME));
        if (!IsValidId(id) || (!File.Exists(profileFile) && !hasConfig))
        {
            return null;
        }

        if (!File.Exists(profileFile))
        {
            var restored = new ProfileInfo(id, id, ProfileColor.Gray, _timeProvider.GetUtcNow(), directory);
            TryWriteProfileFile(restored);
            return restored;
        }

        var file = TryReadProfileFile(profileFile);
        if (file is null)
        {
            return new ProfileInfo(id, id, ProfileColor.Gray, DateTimeOffset.MinValue, directory);
        }

        var name = string.IsNullOrWhiteSpace(file.Name) ? id : file.Name.Trim();
        var color = Enum.IsDefined(file.Color) ? file.Color : ProfileColor.Gray;
        return new ProfileInfo(id, name, color, file.CreatedAt, directory);
    }

    /// <summary>
    /// Reads a description file.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The description, or <see langword="null"/> when it cannot be read.</returns>
    private static ProfileFile? TryReadProfileFile(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<ProfileFile>(File.ReadAllText(path), _json);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Writes the description of a profile.
    /// </summary>
    /// <param name="profile">The profile.</param>
    private static void WriteProfileFile(ProfileInfo profile)
    {
        var file = new ProfileFile { Name = profile.Name, Color = profile.Color, CreatedAt = profile.CreatedAt };
        AtomicFile.WriteAllText(Path.Combine(profile.Directory, PROFILE_FILE_NAME), JsonSerializer.Serialize(file, _json));
    }

    /// <summary>
    /// Writes the description of a profile found without one; a folder that cannot be written keeps the description in
    /// memory only.
    /// </summary>
    /// <param name="profile">The profile.</param>
    private static void TryWriteProfileFile(ProfileInfo profile)
    {
        try
        {
            WriteProfileFile(profile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The profile is still listed; the description is written by its next change.
        }
    }

    /// <summary>
    /// Writes the configuration of a new profile: only its data folder, the rest is filled in by the first setup.
    /// </summary>
    /// <param name="profile">The new profile.</param>
    private void WriteMinimalConfig(ProfileInfo profile)
    {
        var section = new JsonObject { [nameof(SyncBridgeOptions.DataRoot)] = DataRootFor(profile) };
        var root = new JsonObject { [SyncBridgeOptions.SECTION_NAME] = section };
        AtomicFile.WriteAllText(profile.ConfigPath, root.ToJsonString(_json));
    }

    /// <summary>
    /// Gets the data folder of a profile as it is written into its configuration: relative to the profile folder in a
    /// portable installation, so the installation can move, absolute otherwise.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The value of <c>DataRoot</c>.</returns>
    internal string DataRootFor(ProfileInfo profile)
    {
        return Written(Path.GetFullPath(Layout.DataDirectoryOf(profile.Id)), profile.Directory);
    }

    /// <summary>
    /// Makes an identifier no folder has yet.
    /// </summary>
    /// <returns>The identifier.</returns>
    private string NewFreeId()
    {
        for (var attempt = 0; attempt < MAX_ID_ATTEMPTS; attempt++)
        {
            var id = _newId();
            if (IsValidId(id) && !Directory.Exists(Path.Combine(Layout.ProfilesDirectory, id)))
            {
                return id;
            }
        }

        throw LocalizedError.Create(message => new IOException(message), "Profile.NoFreeId", Layout.ProfilesDirectory);
    }

    /// <summary>
    /// Reads the settings file of the application.
    /// </summary>
    /// <returns>Its root object; empty when the file is missing or damaged.</returns>
    private JsonObject ReadSettings()
    {
        try
        {
            return File.Exists(Layout.SettingsPath) &&
                JsonNode.Parse(File.ReadAllText(Layout.SettingsPath), documentOptions: _documentOptions) is JsonObject root
                ? root
                : new JsonObject();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new JsonObject();
        }
    }
}

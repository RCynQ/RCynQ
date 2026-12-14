using System.Text.Json.Nodes;
using FluentAssertions;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Legacy;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Localization;

namespace RCynQ.Core.Tests;

/// <summary>
/// Tests of <see cref="ProfileCatalog.Load"/>: the update from a version without profiles and the repair of folders
/// deleted on disk.
/// </summary>
public sealed class ProfileCatalogLoadTests : IDisposable
{
    /// <summary>The name of the first profile in the tests.</summary>
    private const string DEFAULT_NAME = "Основной";

    /// <summary>The temporary directory.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-profile-load", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>The identifiers the catalog gives to new profiles, in order.</summary>
    private readonly Queue<string> _ids = new(["aaaa0001", "aaaa0002", "aaaa0003"]);

    /// <summary>The clock of the catalog.</summary>
    private readonly TickingClock _clock = new();

    /// <summary>
    /// Verifies that the configuration of a version without profiles becomes the first profile, with the data where it was.
    /// </summary>
    /// <param name="portable">Whether the installation is portable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_Migrates_Legacy_Config_Keeping_Data_Where_It_Is(bool portable)
    {
        var catalog = Catalog(portable);
        var legacy = catalog.Layout.LegacyConfigPath;
        Directory.CreateDirectory(catalog.Layout.ConfigRoot);
        File.WriteAllText(legacy, """{ "SyncBridge": { "NodeId": "ws-old", "ListenPort": 18500 } }""");
        var oldData = ConfigLocations.ResolveDataRoot(new SyncBridgeOptions { NodeId = "ws-old" }, legacy, portable ? _root : null);

        var state = catalog.Load(DEFAULT_NAME);

        state.Notice.Should().Be(ProfileLoadNotice.Migrated);
        var profile = state.Profiles.Should().ContainSingle().Subject;
        profile.Name.Should().Be(DEFAULT_NAME);
        profile.Color.Should().Be(ProfileColor.Blue);
        state.Active.Should().Be(profile);
        catalog.ActiveId.Should().Be(profile.Id);
        var section = JsonNode.Parse(File.ReadAllText(profile.ConfigPath))![SyncBridgeOptions.SECTION_NAME]!;
        section["NodeId"]!.GetValue<string>().Should().Be("ws-old");
        section["ListenPort"]!.GetValue<int>().Should().Be(18500);
        var options = new SyncBridgeOptions { NodeId = "ws-old", DataRoot = section["DataRoot"]!.GetValue<string>() };
        ConfigLocations.ResolveDataRoot(options, profile.ConfigPath, portable ? _root : null).Should().Be(oldData);
        File.Exists(legacy).Should().BeFalse();
        File.Exists(legacy + ConfigurationFileMigrator.BACKUP_SUFFIX).Should().BeTrue();

        var again = catalog.Load(DEFAULT_NAME);

        again.Notice.Should().Be(ProfileLoadNotice.None);
        again.Profiles.Should().ContainSingle().Which.Id.Should().Be(profile.Id);
    }

    /// <summary>
    /// Verifies that a failure in the middle of the update leaves the old configuration working and no half-made profile.
    /// </summary>
    [Fact]
    public void Load_Leaves_Legacy_Config_When_Move_Fails()
    {
        var catalog = Catalog(portable: false);
        var legacy = catalog.Layout.LegacyConfigPath;
        Directory.CreateDirectory(catalog.Layout.ConfigRoot);
        File.WriteAllText(legacy, """{ "SyncBridge": { "NodeId": "ws-old" } }""");
        Directory.CreateDirectory(legacy + ConfigurationFileMigrator.BACKUP_SUFFIX);

        var load = () => catalog.Load(DEFAULT_NAME);

        load.Should().Throw<Exception>();
        File.Exists(legacy).Should().BeTrue();
        Directory.Exists(Path.Combine(catalog.Layout.ProfilesDirectory, "aaaa0001")).Should().BeFalse();
        catalog.ActiveId.Should().BeNull();
    }

    /// <summary>
    /// Verifies that a first start, or a start after every profile was deleted, makes the default profile.
    /// </summary>
    [Fact]
    public void Load_Creates_Default_When_Nothing_Exists()
    {
        var catalog = Catalog(portable: false);

        var state = catalog.Load(DEFAULT_NAME);

        state.Notice.Should().Be(ProfileLoadNotice.CreatedDefault);
        state.Active.Name.Should().Be(DEFAULT_NAME);
        state.Active.Color.Should().Be(ProfileColor.Blue);
        catalog.ActiveId.Should().Be(state.Active.Id);
        File.Exists(state.Active.ConfigPath).Should().BeTrue();
    }

    /// <summary>
    /// Verifies that when the folder of the active profile is gone the first remaining profile opens and the user is told.
    /// </summary>
    [Fact]
    public void Load_Picks_First_When_Active_Folder_Is_Gone()
    {
        var catalog = Catalog(portable: false);
        var first = catalog.Create("Первый", ProfileColor.Blue);
        var second = catalog.Create("Второй", ProfileColor.Green);
        catalog.SetActive(second.Id);
        Directory.Delete(second.Directory, recursive: true);

        var state = catalog.Load(DEFAULT_NAME);

        state.Notice.Should().Be(ProfileLoadNotice.ActiveMissing);
        state.Active.Id.Should().Be(first.Id);
        catalog.ActiveId.Should().Be(first.Id);
    }

    /// <summary>
    /// Verifies that a deleted inactive profile is simply not listed.
    /// </summary>
    [Fact]
    public void Load_Skips_Deleted_Inactive_Profile()
    {
        var catalog = Catalog(portable: false);
        var first = catalog.Create("Первый", ProfileColor.Blue);
        var second = catalog.Create("Второй", ProfileColor.Green);
        catalog.SetActive(first.Id);
        Directory.Delete(second.Directory, recursive: true);

        var state = catalog.Load(DEFAULT_NAME);

        state.Notice.Should().Be(ProfileLoadNotice.None);
        state.Profiles.Select(profile => profile.Id).Should().Equal(first.Id);
        state.Active.Id.Should().Be(first.Id);
    }

    /// <summary>
    /// Verifies that profiles without a stored choice open the first one without a message.
    /// </summary>
    [Fact]
    public void Load_Without_Stored_Choice_Opens_First_Quietly()
    {
        var catalog = Catalog(portable: false);
        var first = catalog.Create("Первый", ProfileColor.Blue);
        catalog.Create("Второй", ProfileColor.Green);

        var state = catalog.Load(DEFAULT_NAME);

        state.Notice.Should().Be(ProfileLoadNotice.None);
        state.Active.Id.Should().Be(first.Id);
        catalog.ActiveId.Should().Be(first.Id);
    }

    /// <summary>
    /// Verifies that a start which finds the profiles taken by another RCynQ process waits for it and then works with the
    /// profile that process made, instead of moving the old configuration into a second profile.
    /// </summary>
    [Fact]
    public void Load_Waits_For_Another_Process_And_Takes_Its_Profile()
    {
        var layout = Layout(portable: false);
        Directory.CreateDirectory(layout.ConfigRoot);
        File.WriteAllText(layout.LegacyConfigPath, """{ "SyncBridge": { "NodeId": "ws-old" } }""");
        var other = new ProfileCatalog(layout, _clock, () => "bbbb0001");
        FileStream? held = new(layout.LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var waits = 0;
        var catalog = new ProfileCatalog(layout, _clock, () => _ids.Dequeue(), _ =>
        {
            // The other process ends its update while this one waits.
            waits++;
            if (held is not null)
            {
                held.Dispose();
                held = null;
                other.Load(DEFAULT_NAME);
            }
        });

        try
        {
            var state = catalog.Load(DEFAULT_NAME);

            waits.Should().BeGreaterThan(0);
            state.Profiles.Should().ContainSingle().Which.Id.Should().Be("bbbb0001");
            state.Active.Id.Should().Be("bbbb0001");
            state.Notice.Should().Be(ProfileLoadNotice.None);
        }
        finally
        {
            held?.Dispose();
        }
    }

    /// <summary>
    /// Verifies that a start does not wait forever for another process that keeps the profiles: it stops with a message
    /// the user can read, and nothing is made.
    /// </summary>
    [Fact]
    public void Load_Gives_Up_When_The_Profiles_Stay_Busy()
    {
        var layout = Layout(portable: false);
        Directory.CreateDirectory(layout.ConfigRoot);
        using var held = new FileStream(layout.LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var waits = 0;
        var catalog = new ProfileCatalog(layout, _clock, () => _ids.Dequeue(), _ => waits++);

        var load = () => catalog.Load(DEFAULT_NAME);

        var error = load.Should().Throw<IOException>().Which;
        LocalizedError.TryRead(error, out var key, out _).Should().BeTrue();
        key.Should().Be("Profile.Busy");
        waits.Should().BeGreaterThan(1);
        Directory.Exists(layout.ProfilesDirectory).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that the relative paths of an old configuration still name the same files after it moved into the
    /// profile folder: the service runs in the folder of its configuration, so they would otherwise point elsewhere.
    /// Absolute paths, paths from the home folder and program names looked up on the <c>PATH</c> stay as they are.
    /// </summary>
    /// <param name="portable">Whether the installation is portable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_Rebases_Relative_Paths_Of_Legacy_Config(bool portable)
    {
        var catalog = Catalog(portable);
        var legacy = catalog.Layout.LegacyConfigPath;
        var legacyDirectory = Path.GetDirectoryName(legacy)!;
        Directory.CreateDirectory(catalog.Layout.ConfigRoot);
        var absolute = Path.Combine(_root, "elsewhere", "known_hosts");
        var config = new JsonObject
        {
            ["syncBridge"] = new JsonObject
            {
                ["NodeId"] = "ws-old",
                ["repositories"] = new JsonArray(new JsonObject { ["Name"] = "app", ["path"] = "../work/app" }),
                ["ssh"] = new JsonObject
                {
                    ["SshExecutable"] = "tools/ssh.exe",
                    ["SshKeygenExecutable"] = "ssh-keygen",
                    ["identityFile"] = "keys/id_ed25519",
                    ["KnownHostsFile"] = absolute,
                    ["AuthorizedKeysPath"] = "~/.ssh/authorized_keys",
                    ["ConfigFile"] = "ssh/ssh_config"
                }
            }
        };
        File.WriteAllText(legacy, config.ToJsonString());

        var profile = catalog.Load(DEFAULT_NAME).Active;

        var section = JsonNode.Parse(File.ReadAllText(profile.ConfigPath))!["syncBridge"]!;
        var ssh = section["ssh"]!;
        foreach (var (value, original) in new[]
        {
            (section["repositories"]![0]!["path"]!.GetValue<string>(), "../work/app"),
            (ssh["SshExecutable"]!.GetValue<string>(), "tools/ssh.exe"),
            (ssh["identityFile"]!.GetValue<string>(), "keys/id_ed25519"),
            (ssh["ConfigFile"]!.GetValue<string>(), "ssh/ssh_config")
        })
        {
            Path.GetFullPath(value, profile.Directory).Should().Be(Path.GetFullPath(original, legacyDirectory));
            Path.IsPathRooted(value).Should().Be(!portable);
        }

        ssh["SshKeygenExecutable"]!.GetValue<string>().Should().Be("ssh-keygen");
        ssh["KnownHostsFile"]!.GetValue<string>().Should().Be(absolute);
        ssh["AuthorizedKeysPath"]!.GetValue<string>().Should().Be("~/.ssh/authorized_keys");
    }

    /// <summary>
    /// Verifies that a backup left by an earlier conversion stays as it is and the update keeps its own copy of the file it
    /// moved next to it, so both can be restored by hand.
    /// </summary>
    [Fact]
    public void Load_Keeps_An_Older_Backup_And_Adds_Its_Own()
    {
        var catalog = Catalog(portable: false);
        var legacy = catalog.Layout.LegacyConfigPath;
        Directory.CreateDirectory(catalog.Layout.ConfigRoot);
        const string OLDER = """{ "SyncBridge": { "NodeId": "source-old" } }""";
        const string CURRENT = """{ "SyncBridge": { "NodeId": "ws-old" } }""";
        File.WriteAllText(legacy + ConfigurationFileMigrator.BACKUP_SUFFIX, OLDER);
        File.WriteAllText(legacy, CURRENT);

        catalog.Load(DEFAULT_NAME);

        File.ReadAllText(legacy + ConfigurationFileMigrator.BACKUP_SUFFIX).Should().Be(OLDER);
        File.ReadAllText(legacy + ".1" + ConfigurationFileMigrator.BACKUP_SUFFIX).Should().Be(CURRENT);
        File.Exists(legacy).Should().BeFalse();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A file still held by the test process; the temporary directory is cleaned by the system.
        }
    }

    /// <summary>
    /// Builds a catalog laid out like an installation in the temporary directory.
    /// </summary>
    /// <param name="portable">Whether the installation is portable: <c>config</c> and <c>data</c> next to each other.</param>
    /// <returns>The catalog.</returns>
    private ProfileCatalog Catalog(bool portable) => new(Layout(portable), _clock, () => _ids.Dequeue());

    /// <summary>
    /// Lays out an installation in the temporary directory.
    /// </summary>
    /// <param name="portable">Whether the installation is portable: <c>config</c> and <c>data</c> next to each other.</param>
    /// <returns>The layout.</returns>
    private ProfileLayout Layout(bool portable)
        => portable
            ? new ProfileLayout(Path.Combine(_root, ConfigLocations.PORTABLE_CONFIG_DIRECTORY), Path.Combine(_root, ConfigLocations.PORTABLE_DATA_DIRECTORY), true)
            : new ProfileLayout(Path.Combine(_root, "appdata"), Path.Combine(_root, "localappdata"), false);

    /// <summary>
    /// A clock that moves one second forward every time it is read.
    /// </summary>
    private sealed class TickingClock : TimeProvider
    {
        /// <summary>The time of the next read.</summary>
        private DateTimeOffset _next = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow()
        {
            var now = _next;
            _next += TimeSpan.FromSeconds(1);
            return now;
        }
    }
}

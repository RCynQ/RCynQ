using System.Text.Json.Nodes;
using FluentAssertions;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Localization;

namespace RCynQ.Core.Tests;

/// <summary>
/// Tests of <see cref="ProfileCatalog"/>: the profiles of a Workstation as folders on disk.
/// </summary>
public sealed class ProfileCatalogTests : IDisposable
{
    /// <summary>The temporary directory.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-profiles", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>The clock of the catalog.</summary>
    private readonly SteppingClock _clock = new(new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero));

    /// <summary>The identifiers the catalog gives to new profiles, in order.</summary>
    private readonly Queue<string> _ids = new(["aaaa0001", "aaaa0002", "aaaa0003"]);

    /// <summary>
    /// Verifies that a new profile gets its folder, its description and a minimal configuration with its own data root.
    /// </summary>
    [Fact]
    public void Create_Writes_Profile_And_Minimal_Config()
    {
        var catalog = Catalog(portable: false);

        var profile = catalog.Create("Работа", ProfileColor.Amber);

        profile.Id.Should().Be("aaaa0001");
        profile.Directory.Should().Be(Path.Combine(_root, "config", "profiles", "aaaa0001"));
        File.Exists(Path.Combine(profile.Directory, ProfileCatalog.PROFILE_FILE_NAME)).Should().BeTrue();
        profile.ConfigPath.Should().Be(Path.Combine(profile.Directory, SyncBridgeOptions.DEFAULT_FILE_NAME));
        ReadDataRoot(profile).Should().Be(Path.Combine(_root, "data", "profiles", "aaaa0001"));

        var listed = catalog.List().Should().ContainSingle().Subject;
        listed.Name.Should().Be("Работа");
        listed.Color.Should().Be(ProfileColor.Amber);
        listed.CreatedAt.Should().Be(_clock.Start);
    }

    /// <summary>
    /// Verifies that profiles of a portable installation keep their data apart, inside the installation.
    /// </summary>
    [Fact]
    public void Portable_Profiles_Get_Own_Data_Folders()
    {
        var catalog = Catalog(portable: true);

        var first = catalog.Create("Основной", ProfileColor.Blue);
        var second = catalog.Create("Работа", ProfileColor.Green);

        ReadDataRoot(first).Should().Be(Path.Combine(_root, "data", "profiles", "aaaa0001"));
        ReadDataRoot(second).Should().Be(Path.Combine(_root, "data", "profiles", "aaaa0002"));
        var raw = JsonNode.Parse(File.ReadAllText(first.ConfigPath))![SyncBridgeOptions.SECTION_NAME]![nameof(SyncBridgeOptions.DataRoot)]!.GetValue<string>();
        Path.IsPathRooted(raw).Should().BeFalse("a portable installation can be moved to another folder or disk");
    }

    /// <summary>
    /// Verifies that the profiles come in the order they were made and that folders that are not profiles are skipped.
    /// </summary>
    [Fact]
    public void List_Orders_By_Creation_And_Skips_Foreign_Folders()
    {
        var catalog = Catalog(portable: false);
        catalog.Create("Первый", ProfileColor.Blue);
        catalog.Create("Второй", ProfileColor.Red);
        var foreign = Directory.CreateDirectory(Path.Combine(_root, "config", "profiles", "НеПрофиль")).FullName;
        File.WriteAllText(Path.Combine(foreign, SyncBridgeOptions.DEFAULT_FILE_NAME), "{}");
        Directory.CreateDirectory(Path.Combine(_root, "config", "profiles", "empty01"));

        catalog.List().Select(profile => profile.Name).Should().Equal("Первый", "Второй");
    }

    /// <summary>
    /// Verifies that a profile folder that lost its description is still listed and gets a new description.
    /// </summary>
    [Fact]
    public void Folder_Without_Profile_File_Gets_One()
    {
        var catalog = Catalog(portable: false);
        var folder = Directory.CreateDirectory(Path.Combine(_root, "config", "profiles", "bbbb0001")).FullName;
        File.WriteAllText(Path.Combine(folder, SyncBridgeOptions.DEFAULT_FILE_NAME), "{}");

        var profile = catalog.List().Should().ContainSingle().Subject;

        profile.Id.Should().Be("bbbb0001");
        profile.Name.Should().Be("bbbb0001");
        profile.Color.Should().Be(ProfileColor.Gray);
        File.Exists(Path.Combine(folder, ProfileCatalog.PROFILE_FILE_NAME)).Should().BeTrue();
    }

    /// <summary>
    /// Verifies that choosing the active profile keeps the other settings of the application file.
    /// </summary>
    [Fact]
    public void SetActive_Keeps_Other_Settings()
    {
        var catalog = Catalog(portable: false);
        var profile = catalog.Create("Работа", ProfileColor.Blue);
        Directory.CreateDirectory(Path.Combine(_root, "config"));
        File.WriteAllText(Path.Combine(_root, "config", ProfileLayout.SETTINGS_FILE_NAME), """{"Language":"ru"}""");

        catalog.SetActive(profile.Id);

        catalog.ActiveId.Should().Be(profile.Id);
        var settings = JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "config", ProfileLayout.SETTINGS_FILE_NAME)))!;
        settings["Language"]!.GetValue<string>().Should().Be("ru");
        settings[ProfileCatalog.ACTIVE_PROFILE_KEY]!.GetValue<string>().Should().Be(profile.Id);
    }

    /// <summary>
    /// Verifies that the active profile cannot be removed while an inactive one can.
    /// </summary>
    [Fact]
    public void Remove_Refuses_Active_Profile()
    {
        var catalog = Catalog(portable: false);
        var active = catalog.Create("Основной", ProfileColor.Blue);
        var other = catalog.Create("Работа", ProfileColor.Green);
        catalog.SetActive(active.Id);

        var removeActive = () => catalog.Remove(active.Id);

        removeActive.Should().Throw<InvalidOperationException>();
        catalog.Remove(other.Id);
        Directory.Exists(other.Directory).Should().BeFalse();
        catalog.List().Select(profile => profile.Id).Should().Equal(active.Id);
    }

    /// <summary>
    /// Verifies that a profile cannot take the name of another one, while it may keep its own.
    /// </summary>
    [Fact]
    public void Update_Rejects_Taken_Name()
    {
        var catalog = Catalog(portable: false);
        catalog.Create("Основной", ProfileColor.Blue);
        var other = catalog.Create("Работа", ProfileColor.Green);

        var rename = () => catalog.Update(other.Id, "основной", ProfileColor.Green);

        KeyOf(rename.Should().Throw<ArgumentException>().Which).Should().Be("Profile.NameTaken");
        var updated = catalog.Update(other.Id, "РАБОТА", ProfileColor.Purple);
        updated.Name.Should().Be("РАБОТА");
        catalog.List().Single(profile => profile.Id == other.Id).Color.Should().Be(ProfileColor.Purple);
    }

    /// <summary>
    /// Verifies that a new profile cannot take a name already in use.
    /// </summary>
    [Fact]
    public void Create_Rejects_Taken_Name()
    {
        var catalog = Catalog(portable: false);
        catalog.Create("Основной", ProfileColor.Blue);

        var create = () => catalog.Create(" ОСНОВНОЙ ", ProfileColor.Red);

        KeyOf(create.Should().Throw<ArgumentException>().Which).Should().Be("Profile.NameTaken");
        catalog.List().Should().ContainSingle();
    }

    /// <summary>
    /// Verifies that when no free identifier turns up the failure carries a text of the language packs, so the window
    /// shows it in the language of the user.
    /// </summary>
    [Fact]
    public void Create_Without_Free_Identifier_Explains_In_The_Language_Of_The_User()
    {
        var catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), false), _clock, () => "aaaa0001");
        catalog.Create("Основной", ProfileColor.Blue);

        var create = () => catalog.Create("Работа", ProfileColor.Green);

        KeyOf(create.Should().Throw<IOException>().Which).Should().Be("Profile.NoFreeId");
        catalog.List().Should().ContainSingle();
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
    /// Builds a catalog in the temporary directory.
    /// </summary>
    /// <param name="portable">Whether the layout is the one of a portable installation.</param>
    /// <returns>The catalog.</returns>
    private ProfileCatalog Catalog(bool portable)
        => new(new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), portable), _clock, () => _ids.Dequeue());

    /// <summary>
    /// Reads the key of the text an exception carries.
    /// </summary>
    /// <param name="error">The exception.</param>
    /// <returns>The key, or <see langword="null"/> for an exception without a text of the language packs.</returns>
    private static string? KeyOf(Exception error) => LocalizedError.TryRead(error, out var key, out _) ? key : null;

    /// <summary>
    /// Reads the data folder a profile configuration resolves to.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The full path of the data folder.</returns>
    private static string ReadDataRoot(ProfileInfo profile)
    {
        var dataRoot = JsonNode.Parse(File.ReadAllText(profile.ConfigPath))![SyncBridgeOptions.SECTION_NAME]![nameof(SyncBridgeOptions.DataRoot)]!.GetValue<string>();
        return ConfigLocations.ResolveDataRoot(new SyncBridgeOptions { DataRoot = dataRoot }, profile.ConfigPath, null);
    }

    /// <summary>
    /// A clock that moves one minute forward every time it is read, so profiles made one after another differ in time.
    /// </summary>
    private sealed class SteppingClock : TimeProvider
    {
        /// <summary>The time of the next read.</summary>
        private DateTimeOffset _next;

        /// <summary>
        /// Initializes a new instance of the <see cref="SteppingClock"/> class.
        /// </summary>
        /// <param name="start">The time of the first read.</param>
        public SteppingClock(DateTimeOffset start)
        {
            Start = start;
            _next = start;
        }

        /// <summary>Gets the time of the first read.</summary>
        public DateTimeOffset Start { get; }

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow()
        {
            var now = _next;
            _next += TimeSpan.FromMinutes(1);
            return now;
        }
    }
}

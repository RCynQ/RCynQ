using FluentAssertions;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Services.Configuration;

namespace RCynQ.UI.Tests.Configuration;

/// <summary>
/// Tests of <see cref="ProfileStartup"/>: which configuration the application starts with.
/// </summary>
public sealed class ProfileStartupTests : IDisposable
{
    /// <summary>The temporary folder laid out like a portable installation.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-profile-startup", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>
    /// Verifies that an explicit configuration turns the profiles off and keeps the settings next to it.
    /// </summary>
    [Fact]
    public void Explicit_Config_Has_No_Profiles()
    {
        var config = Path.Combine(_root, "node", SyncBridgeOptions.DEFAULT_FILE_NAME);
        var args = new[] { "--config", config };

        ProfileStartup.ResolveLayout(args).Should().BeNull();
        var result = ProfileStartup.Resolve(args, null, TestTexts.English, TimeProvider.System);

        result.Catalog.Should().BeNull();
        result.State.Should().BeNull();
        result.ConfigPath.Should().Be(config);
        result.UiSettingsPath.Should().Be(Path.Combine(_root, "node", JsonUiSettingsStore.FILE_NAME));
    }

    /// <summary>
    /// Verifies that the first start of a portable installation makes the default profile and opens it.
    /// </summary>
    [Fact]
    public void First_Start_Makes_The_Default_Profile()
    {
        var layout = new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), true);

        var result = ProfileStartup.Resolve(Array.Empty<string>(), layout, TestTexts.English, TimeProvider.System);

        result.Catalog.Should().NotBeNull();
        result.State!.Notice.Should().Be(ProfileLoadNotice.CreatedDefault);
        result.State.Active.Name.Should().Be(TestTexts.English.Get("Profile.DefaultName"));
        Path.GetDirectoryName(Path.GetDirectoryName(result.ConfigPath)).Should().Be(Path.Combine(_root, "config", "profiles"));
        result.ConfigPath.Should().Be(result.State.Active.ConfigPath);
        result.UiSettingsPath.Should().Be(Path.Combine(_root, "config", "ui-settings.json"));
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
            // Best effort cleanup.
        }
    }
}

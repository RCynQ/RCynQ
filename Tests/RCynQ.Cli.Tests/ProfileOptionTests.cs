using CliFx.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using RCynQ.Cli.Hosting;
using RCynQ.Cli.Services;
using RCynQ.Cli.Tests.Support;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Core.Exceptions;
using RCynQ.Localization;
using RCynQ.Sync.Configuration;

namespace RCynQ.Cli.Tests;

/// <summary>
/// Tests of the <c>--profile</c> option: the command line works with the active Workstation profile or the one named,
/// and an explicit configuration file turns the profiles off.
/// </summary>
public sealed class ProfileOptionTests : IDisposable
{
    /// <summary>The temporary folder laid out like a portable installation.</summary>
    private readonly string _root = Directory.CreateTempSubdirectory("rcynq-profile-cli-").FullName;

    /// <summary>The catalog of the profiles.</summary>
    private readonly ProfileCatalog _catalog;

    /// <summary>The first profile, active.</summary>
    private readonly ProfileInfo _main;

    /// <summary>The second profile.</summary>
    private readonly ProfileInfo _work;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileOptionTests"/> class with two profiles.
    /// </summary>
    public ProfileOptionTests()
    {
        _catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), true), TimeProvider.System);
        _main = _catalog.Create("Main", ProfileColor.Blue);
        _work = _catalog.Create("Работа", ProfileColor.Green);
        _catalog.SetActive(_main.Id);
    }

    /// <summary>
    /// Verifies that a profile is found by its name without regard to case, or by its identifier.
    /// </summary>
    [Fact]
    public void Named_Profile_Is_Chosen()
    {
        ConfigurationFileEditor.ResolveProfilePath(_catalog, "работа", TestTexts.English).Should().Be(_work.ConfigPath);
        ConfigurationFileEditor.ResolveProfilePath(_catalog, _work.Id, TestTexts.English).Should().Be(_work.ConfigPath);
    }

    /// <summary>
    /// Verifies that without the option the active profile is used.
    /// </summary>
    [Fact]
    public void Active_Profile_Is_The_Default()
    {
        ConfigurationFileEditor.ResolveProfilePath(_catalog, null, TestTexts.English).Should().Be(_main.ConfigPath);
    }

    /// <summary>
    /// Verifies that an unknown profile is an error that lists the profiles there are.
    /// </summary>
    [Fact]
    public void Unknown_Profile_Is_Reported()
    {
        var resolve = () => ConfigurationFileEditor.ResolveProfilePath(_catalog, "нет", TestTexts.English);

        var error = resolve.Should().Throw<SyncBridgeException>().Which;
        TestTexts.English.Describe(error).Should().Be(TestTexts.English.Format("Cli.Profile.NotFound", "нет", "Main, Работа"));
    }

    /// <summary>
    /// Verifies that an explicit configuration file is used as it is.
    /// </summary>
    [Fact]
    public void Explicit_Config_Is_Used()
    {
        new ConfigPathResolver(TestTexts.English, _catalog).Resolve("x.json", null).Should().Be(Path.GetFullPath("x.json"));
    }

    /// <summary>
    /// Verifies that the option is refused, not passed over, where the configuration is chosen without profiles: with an
    /// explicit configuration file, or without profiles at all (<c>RCYNQ_CONFIG</c>, <c>./syncbridge.json</c>).
    /// </summary>
    [Fact]
    public void Profile_Is_Refused_Where_Profiles_Are_Off()
    {
        var withConfig = () => new ConfigPathResolver(TestTexts.English, _catalog).Resolve("x.json", "работа");
        var withoutProfiles = () => new ConfigPathResolver(TestTexts.English, null).Resolve(null, "работа");

        foreach (var resolve in new[] { withConfig, withoutProfiles })
        {
            var error = resolve.Should().Throw<SyncBridgeException>().Which;
            TestTexts.English.Describe(error).Should().Be(TestTexts.English.Get("Cli.Profile.WithConfig"));
        }
    }

    /// <summary>
    /// Verifies that the configuration file of a version without profiles, named by lines an invitation of that version
    /// wrote into <c>authorized_keys</c>, leads to the active profile once it moved there.
    /// </summary>
    [Fact]
    public void Moved_Config_Of_An_Earlier_Version_Leads_To_The_Active_Profile()
    {
        _catalog.SetActive(_work.Id);
        var resolver = new ConfigPathResolver(TestTexts.English, _catalog);

        resolver.Resolve(_catalog.Layout.LegacyConfigPath, null).Should().Be(_work.ConfigPath);
        ConfigurationFileEditor.ResolvePath(_catalog.Layout.LegacyConfigPath, _catalog, null, TestTexts.English).Should().Be(_work.ConfigPath);

        File.WriteAllText(_catalog.Layout.LegacyConfigPath, "{}");
        resolver.Resolve(_catalog.Layout.LegacyConfigPath, null).Should().Be(Path.GetFullPath(_catalog.Layout.LegacyConfigPath));
    }

    /// <summary>
    /// Verifies that a command given both a configuration file and a profile stops with the reason and does nothing.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Command_With_Config_And_Profile_Is_Refused()
    {
        var other = Path.Combine(_root, "other.json");

        var (code, _, error) = await RunAsync("role", "set", "relay", "--config", other, "--profile", "Работа");

        code.Should().NotBe(0);
        error.Should().Contain(TestTexts.English.Get("Cli.Profile.WithConfig"));
        File.Exists(other).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a command takes the configuration of the profile named on the command line.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Command_Works_With_The_Named_Profile()
    {
        var (code, _, error) = await RunAsync("config", "validate", "--profile", "Работа");

        code.Should().Be(2, "the new profile is not set up yet");
        error.Should().Contain(_work.ConfigPath);
    }

    /// <summary>
    /// Verifies that the role cannot leave Workstation while there are several profiles, and that an explicit
    /// configuration file is not affected.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Role_Is_Locked_With_Two_Profiles()
    {
        var (code, _, error) = await RunAsync("role", "set", "relay");

        code.Should().Be(1);
        error.Should().Contain(TestTexts.English.Get("Profile.RoleLocked"));
        File.ReadAllText(_main.ConfigPath).Should().NotContain("Relay");

        var other = Path.Combine(_root, "other.json");
        (await RunAsync("role", "set", "relay", "--config", other)).Code.Should().Be(0);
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

    /// <summary>
    /// Runs the command line with the profiles of the test.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The exit code, standard output and standard error.</returns>
    private async Task<(int Code, string Output, string Error)> RunAsync(params string[] args)
    {
        using var console = new FakeInMemoryConsole();
        var resolver = new ConfigPathResolver(TestTexts.English, _catalog);
        var application = CliHost.CreateApplication(new TestNodeContextFactory(_ => { }), TestTexts.English, console, services => services.AddSingleton<IConfigPathResolver>(resolver));
        var code = await application.RunAsync(args, new Dictionary<string, string>());
        return (code, console.ReadOutputString(), console.ReadErrorString());
    }
}

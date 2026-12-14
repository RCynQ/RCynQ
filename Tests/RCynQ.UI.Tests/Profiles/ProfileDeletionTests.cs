using FluentAssertions;
using NSubstitute;
using RCynQ.Core.Abstractions.Processes;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Services.Hosting;
using RCynQ.UI.Services.Profiles;

namespace RCynQ.UI.Tests.Profiles;

/// <summary>
/// Tests of <see cref="ProfileDeletion"/>: a profile goes through <c>rcynq node reset</c>, which keeps the keys other
/// profiles share.
/// </summary>
public sealed class ProfileDeletionTests : IDisposable
{
    /// <summary>The temporary folder of the profiles.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-profile-deletion", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>The profiles.</summary>
    private readonly ProfileCatalog _catalog;

    /// <summary>Runs the command line tool.</summary>
    private readonly IProcessRunner _runner = Substitute.For<IProcessRunner>();

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileDeletionTests"/> class.
    /// </summary>
    public ProfileDeletionTests()
    {
        _catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), true), TimeProvider.System);
    }

    /// <summary>
    /// Verifies that a set-up profile is reset by the command line tool, named and confirmed by its node.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Set_Up_Profile_Is_Reset_By_The_Command_Line()
    {
        var profile = _catalog.Create("Work", ProfileColor.Green);
        File.WriteAllText(profile.ConfigPath, """{ "SyncBridge": { "NodeId": "ws-b", "DataRoot": "data" } }""");
        _runner.RunAsync(Arg.Any<ProcessSpec>(), Arg.Any<CancellationToken>()).Returns(new ProcessResult(0, "done", string.Empty));

        var result = await Create().DeleteAsync(profile, CancellationToken.None);

        result.Succeeded.Should().BeTrue();
        result.Message.Should().Be(TestTexts.English.Format("Profile.Deleted", "Work"));
        await _runner.Received(1).RunAsync(
            Arg.Is<ProcessSpec>(spec => spec.FileName == "dotnet" &&
                spec.Arguments.SequenceEqual(new[] { "rcynq.dll", "node", "reset", "--profile", profile.Id, "--confirm", "ws-b" })),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that what became of the lines in authorized_keys is shown: when the tool could not remove them, the user
    /// has to know.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Access_Line_Of_The_Tool_Is_Shown()
    {
        var profile = _catalog.Create("Work", ProfileColor.Green);
        File.WriteAllText(profile.ConfigPath, """{ "SyncBridge": { "NodeId": "ws-b" } }""");
        var output = string.Join(Environment.NewLine, "Node ws-b will be reset", "  - keys", "Lines were not removed: database busy", "Node ws-b was reset", string.Empty);
        _runner.RunAsync(Arg.Any<ProcessSpec>(), Arg.Any<CancellationToken>()).Returns(new ProcessResult(0, output, string.Empty));

        var result = await Create().DeleteAsync(profile, CancellationToken.None);

        result.Succeeded.Should().BeTrue();
        result.Message.Should().StartWith(TestTexts.English.Format("Profile.Deleted", "Work")).And.Contain("Lines were not removed: database busy");
    }

    /// <summary>
    /// Verifies that a failed reset reports what the command line tool said.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Failed_Reset_Reports_The_Tool()
    {
        var profile = _catalog.Create("Work", ProfileColor.Green);
        File.WriteAllText(profile.ConfigPath, """{ "SyncBridge": { "NodeId": "ws-b" } }""");
        _runner.RunAsync(Arg.Any<ProcessSpec>(), Arg.Any<CancellationToken>()).Returns(new ProcessResult(1, string.Empty, "service runs"));

        var result = await Create().DeleteAsync(profile, CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.Message.Should().Contain("service runs");
    }

    /// <summary>
    /// Verifies that a profile that was never set up has no node to reset and is simply removed.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Profile_Without_Node_Is_Removed_Without_The_Tool()
    {
        _catalog.SetActive(_catalog.Create("Main", ProfileColor.Blue).Id);
        var profile = _catalog.Create("Work", ProfileColor.Green);

        var result = await Create().DeleteAsync(profile, CancellationToken.None);

        result.Succeeded.Should().BeTrue();
        Directory.Exists(profile.Directory).Should().BeFalse();
        await _runner.DidNotReceive().RunAsync(Arg.Any<ProcessSpec>(), Arg.Any<CancellationToken>());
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
    /// Creates the deletion under test.
    /// </summary>
    /// <returns>The deletion.</returns>
    private ProfileDeletion Create() => new(TestTexts.English, _catalog, _runner, new ServiceLaunchCommand("dotnet", ["rcynq.dll"]));
}

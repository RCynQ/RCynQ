using FluentAssertions;
using NSubstitute;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Hosting;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.Tests.Support;

namespace RCynQ.UI.Tests.Profiles;

/// <summary>
/// Tests of <see cref="ProfileSwitcher"/>: the steps of a switch of the Workstation profile, in order and never too fast
/// to see.
/// </summary>
public sealed class ProfileSwitcherTests : IDisposable
{
    /// <summary>The temporary directory.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-switcher-tests", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>The clock of the switcher.</summary>
    private readonly ManualTimers _time = new();

    /// <summary>The controller of the service.</summary>
    private readonly IServiceController _controller = Substitute.For<IServiceController>();

    /// <summary>The profiles.</summary>
    private readonly IProfileCatalog _catalog = Substitute.For<IProfileCatalog>();

    /// <summary>Tells whether an operation holds the working tree.</summary>
    private readonly IWorkingTreeBusyProbe _probe = Substitute.For<IWorkingTreeBusyProbe>();

    /// <summary>The steps the switcher reported.</summary>
    private readonly List<ProfileSwitchProgress> _steps = new();

    /// <summary>What happened, in order.</summary>
    private readonly List<string> _calls = new();

    /// <summary>The profile the switch starts from.</summary>
    private readonly ProfileInfo _from;

    /// <summary>The profile the switch goes to.</summary>
    private readonly ProfileInfo _to;

    /// <summary>The configuration of the active profile.</summary>
    private readonly ActiveConfigPath _active;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileSwitcherTests"/> class with two configured profiles.
    /// </summary>
    public ProfileSwitcherTests()
    {
        _from = Profile("aaaa0001", "Main", "ws-a");
        _to = Profile("aaaa0002", "Work", "ws-b");
        _active = new ActiveConfigPath(_from.ConfigPath);
        _controller.StopAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _calls.Add("stop");
            return Task.CompletedTask;
        });
        _catalog.When(catalog => catalog.SetActive(Arg.Any<string>())).Do(call => _calls.Add("active " + call.Arg<string>()));
        _controller.EnsureRunningAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _calls.Add("start " + Path.GetFileName(Path.GetDirectoryName(_active.ConfigPath)));
            return Task.FromResult(new ServiceStartResult(ServiceStartOutcome.Started, "started"));
        });
    }

    /// <summary>
    /// Verifies the three steps of a switch without a running operation and their order: the old service stops before
    /// the new profile becomes active, and the new one starts after that.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Steps_Without_Operation_Are_Stop_Start_Load()
    {
        var result = await RunAsync(Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None));

        result.Should().Be(new ProfileSwitchResult(true, null));
        _steps.Select(step => (step.Step, step.Number, step.Count)).Should().Equal(
            (ProfileSwitchStep.Stopping, 1, 3),
            (ProfileSwitchStep.Starting, 2, 3),
            (ProfileSwitchStep.Loading, 3, 3));
        _steps[0].Text.Should().Be(TestTexts.English.Format("Profile.Step.Stopping", "Main"));
        _steps[1].Text.Should().Be(TestTexts.English.Format("Profile.Step.Starting", "Work"));
        _steps[2].Text.Should().Be(TestTexts.English.Format("Profile.Step.Loading", "Work"));
        _calls.Should().Equal("stop", "active aaaa0002", "start aaaa0002", "reload");
        _active.ConfigPath.Should().Be(_to.ConfigPath);
    }

    /// <summary>
    /// Verifies that a switch waits while an operation holds the working tree of the old profile, and says so first.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Waits_While_Working_Tree_Is_Busy()
    {
        _probe.IsBusy(Arg.Any<string>()).Returns(true, true, true, false);

        var result = await RunAsync(Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None));

        result.Succeeded.Should().BeTrue();
        _steps.Select(step => (step.Step, step.Number, step.Count)).Should().Equal(
            (ProfileSwitchStep.WaitingForOperation, 1, 4),
            (ProfileSwitchStep.Stopping, 2, 4),
            (ProfileSwitchStep.Starting, 3, 4),
            (ProfileSwitchStep.Loading, 4, 4));
        _steps[0].Text.Should().Be(TestTexts.English.Get("Profile.Step.Waiting"));
        _probe.Received(4).IsBusy(Path.Combine(_root, "aaaa0001", "data", "working-tree.lock"));
    }

    /// <summary>
    /// Verifies that a switch that has nothing to wait for still takes the shortest time the eye can follow.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Takes_At_Least_400_Ms()
    {
        var switching = Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None);
        await Settle();

        _time.Advance(TimeSpan.FromMilliseconds(399));
        await Settle();
        switching.IsCompleted.Should().BeFalse();

        _time.Advance(TimeSpan.FromMilliseconds(1));
        await Settle();
        switching.IsCompleted.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that a second switch asked for while one runs (a quick second click) does nothing.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Second_Switch_While_Switching_Is_Ignored()
    {
        var switcher = Create();
        var first = switcher.SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None);

        switcher.IsSwitching.Should().BeTrue();
        var second = await switcher.SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None);

        second.Should().Be(new ProfileSwitchResult(false, null));
        (await RunAsync(first)).Succeeded.Should().BeTrue();
        await _controller.Received(1).StopAsync(Arg.Any<CancellationToken>());
        switcher.IsSwitching.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that when the service of the new profile does not start the new profile stays active, nothing is
    /// loaded, and the reason comes back.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Start_Failure_Returns_Error_And_Keeps_New_Profile_Active()
    {
        _controller.EnsureRunningAsync(Arg.Any<CancellationToken>()).Returns(new ServiceStartResult(ServiceStartOutcome.Failed, "boom"));

        var result = await RunAsync(Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None));

        result.Should().Be(new ProfileSwitchResult(false, "boom"));
        _catalog.Received(1).SetActive(_to.Id);
        _active.ConfigPath.Should().Be(_to.ConfigPath);
        _calls.Should().NotContain("reload");
    }

    /// <summary>
    /// Verifies that a new profile that is not set up yet is not started: the window opens its first setup.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task New_Profile_Is_Not_Started_Before_Setup()
    {
        File.WriteAllText(_to.ConfigPath, """{ "SyncBridge": { "DataRoot": "data" } }""");

        var result = await RunAsync(Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None));

        result.Succeeded.Should().BeTrue();
        await _controller.DidNotReceive().EnsureRunningAsync(Arg.Any<CancellationToken>());
        _calls.Should().Equal("stop", "active aaaa0002", "reload");
    }

    /// <summary>
    /// Verifies that a service started outside the application, which the switch cannot stop, refuses the switch at once
    /// and leaves everything as it was.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Service_Started_Elsewhere_Refuses_At_Once()
    {
        _controller.Status.Returns(ServiceControllerStatus.Attached);
        _controller.IsManaged.Returns(false);

        var result = await Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None);

        result.Should().Be(new ProfileSwitchResult(false, TestTexts.English.Get("Profile.SwitchNotManaged"), Changed: false));
        await _controller.DidNotReceive().StopAsync(Arg.Any<CancellationToken>());
        _catalog.DidNotReceive().SetActive(Arg.Any<string>());
        _active.ConfigPath.Should().Be(_from.ConfigPath);
    }

    /// <summary>
    /// Verifies that a failure while the window loads the new profile ends the switch with its reason instead of
    /// escaping it.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Failed_Reload_Is_Reported()
    {
        var result = await RunAsync(Create().SwitchAsync(_from, _to, () => throw new IOException("lost"), Progress(), CancellationToken.None));

        result.Succeeded.Should().BeFalse();
        result.Changed.Should().BeTrue();
        result.Error.Should().Contain("lost");
        _active.ConfigPath.Should().Be(_to.ConfigPath);
    }

    /// <summary>
    /// Verifies that when the choice of the active profile cannot be stored the switch still goes on: only the next
    /// start opens the old profile.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Unstored_Choice_Still_Switches()
    {
        _catalog.When(catalog => catalog.SetActive(Arg.Any<string>())).Do(_ => throw new UnauthorizedAccessException("read-only"));

        var result = await RunAsync(Create().SwitchAsync(_from, _to, Reload, Progress(), CancellationToken.None));

        result.Succeeded.Should().BeTrue();
        _active.ConfigPath.Should().Be(_to.ConfigPath);
        _calls.Should().Contain("reload");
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
    /// Creates the switcher under test.
    /// </summary>
    /// <returns>The switcher.</returns>
    private ProfileSwitcher Create() => new(TestTexts.English, _controller, _catalog, _active, _probe, _time, _ => { });

    /// <summary>
    /// Loads the window again, as the main window does after a switch.
    /// </summary>
    /// <returns>A completed task.</returns>
    private Task Reload()
    {
        _calls.Add("reload");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Makes the receiver of the steps.
    /// </summary>
    /// <returns>A progress that records each step at once.</returns>
    private IProgress<ProfileSwitchProgress> Progress() => new RecordingProgress(_steps);

    /// <summary>
    /// Moves the clock until a switch ends.
    /// </summary>
    /// <param name="switching">The switch.</param>
    /// <returns>Its result.</returns>
    private async Task<ProfileSwitchResult> RunAsync(Task<ProfileSwitchResult> switching)
    {
        for (var step = 0; step < 200 && !switching.IsCompleted; step++)
        {
            await Settle();
            _time.Advance(TimeSpan.FromMilliseconds(50));
        }

        await Settle();
        switching.IsCompleted.Should().BeTrue("the clock moved far enough");
        return await switching;
    }

    /// <summary>
    /// Lets the continuations of fired timers run.
    /// </summary>
    /// <returns>A task that completes shortly.</returns>
    private static async Task Settle()
    {
        for (var i = 0; i < 5; i++)
        {
            await Task.Delay(1);
        }
    }

    /// <summary>
    /// Writes a configured profile with its own data folder.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="name">The name.</param>
    /// <param name="nodeId">The node of the profile.</param>
    /// <returns>The profile.</returns>
    private ProfileInfo Profile(string id, string name, string nodeId)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, id)).FullName;
        var profile = new ProfileInfo(id, name, ProfileColor.Blue, DateTimeOffset.UnixEpoch, folder);
        File.WriteAllText(profile.ConfigPath, $$"""{ "SyncBridge": { "NodeId": "{{nodeId}}", "DataRoot": "data" } }""");
        return profile;
    }

    /// <summary>
    /// A progress that records every report at once, on the calling thread.
    /// </summary>
    private sealed class RecordingProgress : IProgress<ProfileSwitchProgress>
    {
        /// <summary>The reports.</summary>
        private readonly List<ProfileSwitchProgress> _steps;

        /// <summary>
        /// Initializes a new instance of the <see cref="RecordingProgress"/> class.
        /// </summary>
        /// <param name="steps">The list the reports go to.</param>
        public RecordingProgress(List<ProfileSwitchProgress> steps) => _steps = steps;

        /// <inheritdoc />
        public void Report(ProfileSwitchProgress value) => _steps.Add(value);
    }
}

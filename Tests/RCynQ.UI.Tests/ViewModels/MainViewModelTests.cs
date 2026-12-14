using System.ComponentModel;
using FluentAssertions;
using NSubstitute;
using RCynQ.Core.Api;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Diagnostics;
using RCynQ.Core.Enums;
using RCynQ.Core.Events;
using RCynQ.Core.State;
using RCynQ.Localization;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Api;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.Services.Events;
using RCynQ.UI.Services.Hosting;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.Tests.Support;
using RCynQ.UI.ViewModels;
using RCynQ.UI.ViewModels.Navigation;
using RCynQ.UI.ViewModels.Pages;
using RCynQ.UI.ViewModels.Profiles;
using RCynQ.UI.ViewModels.Repositories;
using RCynQ.UI.ViewModels.Setup;

namespace RCynQ.UI.Tests.ViewModels;

/// <summary>
/// Tests of <see cref="MainViewModel"/>: service start, setup, role adaptation and routing of live hub events.
/// </summary>
public sealed class MainViewModelTests : IDisposable
{
    /// <summary>The API substitute.</summary>
    private readonly IServiceApiClient _api = Substitute.For<IServiceApiClient>();

    /// <summary>The event stream substitute.</summary>
    private readonly INodeEventStream _events = Substitute.For<INodeEventStream>();

    /// <summary>The service controller substitute.</summary>
    private readonly IServiceController _controller = Substitute.For<IServiceController>();

    /// <summary>The temporary directory.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-main-tests", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>The configuration file.</summary>
    private readonly string _configPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainViewModelTests"/> class.
    /// </summary>
    public MainViewModelTests()
    {
        _configPath = Path.Combine(_root, "syncbridge.json");
        File.WriteAllText(_configPath, """{ "SyncBridge": { "NodeId": "node-1", "Role": "Relay" } }""");
        _controller.ConfigPath.Returns(_configPath);
        _controller.EnsureRunningAsync(Arg.Any<CancellationToken>()).Returns(new ServiceStartResult(ServiceStartOutcome.AlreadyRunning, "running"));
    }

    /// <summary>
    /// Verifies that the minimal configuration of a new Workstation profile (only its data folder) opens the first setup
    /// without starting the service and without an error.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Minimal_Profile_Config_Opens_Setup_Without_Error()
    {
        File.WriteAllText(_configPath, """{ "SyncBridge": { "DataRoot": "../../data/profiles/aaaa0001" } }""");
        var main = Create();

        await main.InitializeAsync();

        main.IsSetupVisible.Should().BeTrue();
        main.StartupError.Should().BeNull();
        await _controller.DidNotReceive().EnsureRunningAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that when the new profile does not start the window stays on it, shows why and offers the way back, and
    /// that the way back switches to the profile it came from.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Return_Command_Switches_Back_After_Failure()
    {
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(new ProfileSwitchResult(false, "boom"));
        switcher.SwitchAsync(second, first, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(new ProfileSwitchResult(true, null));

        await main.SwitchProfileAsync(second);

        main.ActiveProfile.Should().Be(second);
        main.StartupError.Should().Be("boom");
        main.ReturnProfile.Should().Be(first);
        main.ReturnText.Should().Be(TestTexts.Russian.Format("Profile.ReturnTo", "Main"));
        main.IsSwitchingProfile.Should().BeFalse();

        await main.ReturnToProfileCommand.ExecuteAsync(null);

        await switcher.Received(1).SwitchAsync(second, first, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>());
        main.ActiveProfile.Should().Be(first);
        main.ReturnProfile.Should().BeNull();
    }

    /// <summary>
    /// Verifies that a profile whose data folder was deleted while its configuration stayed is still started, and the
    /// window warns that its neighbours no longer know it.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Lost_Profile_Data_Is_Reported()
    {
        File.WriteAllText(_configPath, """{ "SyncBridge": { "NodeId": "ws-a", "DataRoot": "gone", "Chain": [ { "Name": "origin", "PeerNodeId": "origin-1", "PeerRole": "Origin", "Host": "10.0.0.1" } ] } }""");
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        var main = Create(Substitute.For<IProfileSwitcher>());
        main.ActiveProfile = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);

        await main.InitializeAsync();

        main.ProfileNotice.Should().Be(TestTexts.Russian.Get("Profile.DataLost"));
        main.HasProfileNotice.Should().BeTrue();
        await _controller.Received(1).EnsureRunningAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that a new profile opened by a switch is offered a node identifier ending with its own identifier, not
    /// with the identifier of the profile the switch came from: two profiles never introduce themselves as one node.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task New_Profile_Setup_Offers_Its_Own_Node_Id()
    {
        var catalog = new ProfileCatalog(new ProfileLayout(Path.Combine(_root, "config"), Path.Combine(_root, "data"), true), TimeProvider.System);
        var main = catalog.Create("Main", ProfileColor.Blue);
        File.WriteAllText(main.ConfigPath, """{ "SyncBridge": { "NodeId": "ws-main", "Role": "Workstation" } }""");
        var made = catalog.Create("Work", ProfileColor.Green);
        var current = main.ConfigPath;
        _controller.ConfigPath.Returns(_ => current);
        var switcher = Substitute.For<IProfileSwitcher>();
        switcher.SwitchAsync(main, made, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                current = made.ConfigPath;
                await call.Arg<Func<Task>>()();
                return new ProfileSwitchResult(true, null);
            });
        var cards = new ProfilesViewModel(TestTexts.Russian, catalog, Substitute.For<IDialogService>(), Substitute.For<IProfileDeletion>(), _ => Task.CompletedTask);
        var window = Create(switcher, cards);
        window.ActiveProfile = main;

        await window.SwitchProfileAsync(made);

        window.IsSetupVisible.Should().BeTrue();
        window.Setup.NodeId.Should().EndWith("-" + made.Id);
        window.Setup.IsRoleLocked.Should().BeTrue();
        window.ActiveProfile.Should().Be(made);
    }

    /// <summary>
    /// Verifies that a switch that throws does not take the window down: it shows why and offers the way back.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Switch_That_Throws_Shows_The_Error()
    {
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns<Task<ProfileSwitchResult>>(_ => throw new IOException("disk"));

        var switching = () => main.SwitchProfileAsync(second);

        await switching.Should().NotThrowAsync();
        main.StartupError.Should().Contain("disk");
        main.ReturnProfile.Should().Be(first);
        main.IsSwitchingProfile.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a switch that changed nothing (the service runs outside the application) keeps the profile and says
    /// why next to the cards.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Refused_Switch_Keeps_The_Profile()
    {
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        main.ProfileNotice = "old";
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(new ProfileSwitchResult(false, "not ours", Changed: false));

        await main.SwitchProfileAsync(second);

        main.ActiveProfile.Should().Be(first);
        main.AccentColor.Should().Be(ProfileColor.Blue);
        main.StartupError.Should().Be("not ours");
        main.ReturnProfile.Should().BeNull();
        main.ProfileNotice.Should().Be("old", "the message is about the profile that stays");
    }

    /// <summary>
    /// Verifies that a message about the profile the switch left (its data were lost, it replaced a missing one) is not
    /// carried over to the profile the switch opened, whether that profile started or not.
    /// </summary>
    /// <param name="started">Whether the new profile started.</param>
    /// <returns>A task representing the test.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Switch_Drops_The_Message_Of_The_Profile_It_Left(bool started)
    {
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        main.ProfileNotice = TestTexts.Russian.Get("Profile.DataLost");
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                if (!started)
                {
                    return new ProfileSwitchResult(false, "boom");
                }

                await call.Arg<Func<Task>>()();
                return new ProfileSwitchResult(true, null);
            });

        await main.SwitchProfileAsync(second);

        main.ActiveProfile.Should().Be(second);
        main.ProfileNotice.Should().BeNull();
        main.HasProfileNotice.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that the tabs stay where they are while the profile switches: neither the strip, nor the "…" menu, nor a
    /// link of a page leaves the page the switch is shown on; afterwards they work again.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Tabs_Stay_While_The_Profile_Switches()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Relay));
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher);
        await main.InitializeAsync();
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        var finish = new TaskCompletionSource<ProfileSwitchResult>();
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(finish.Task);
        var overview = main.SelectedTab;
        var other = main.Tabs.First(tab => tab.IsAvailable && tab != overview);

        var switching = main.SwitchProfileAsync(second);
        main.SelectTabCommand.CanExecute(other).Should().BeFalse();
        main.RefreshCommand.CanExecute(null).Should().BeFalse("a refresh would start the service the switch is replacing");
        main.SelectTabCommand.Execute(other);
        main.Navigate(other.Key);

        main.SelectedTab.Should().BeSameAs(overview);

        finish.SetResult(new ProfileSwitchResult(true, null));
        await switching;
        main.SelectTabCommand.CanExecute(other).Should().BeTrue();
        main.SelectTabCommand.Execute(other);
        main.SelectedTab.Should().BeSameAs(other);
    }

    /// <summary>
    /// Verifies that the requests still on their way to the service of the profile left (the check of the links, the
    /// question to the Origin), which fail when that service stops, show no error: neither during the switch nor on the
    /// new profile, also when they fail after it loaded.
    /// </summary>
    /// <param name="failsAfterLoad">Whether the requests fail after the window loaded the new profile.</param>
    /// <returns>A task representing the test.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Requests_Cut_Off_By_The_Switch_Show_No_Error(bool failsAfterLoad)
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(TestData.Status());
        _api.GetLinksAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkDto>());
        var check = new TaskCompletionSource<IReadOnlyList<LinkState>>();
        _api.GetLinkStatusAsync(Arg.Any<CancellationToken>()).Returns(check.Task, Task.FromResult<IReadOnlyList<LinkState>>(Array.Empty<LinkState>()));
        var origin = new TaskCompletionSource<RepositoryListDto>();
        _api.GetRepositoriesAsync(false, Arg.Any<CancellationToken>()).Returns(Repositories("app", ("app", true)));
        _api.GetRepositoriesAsync(true, Arg.Any<CancellationToken>()).Returns(origin.Task, Task.FromResult(Repositories("app", ("app", true))));
        var repositories = new RepositoriesViewModel(TestTexts.Russian, _api, Substitute.For<IDialogService>());
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher, repositories: repositories);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        await main.InitializeAsync();
        var refused = new HttpRequestException("No connection could be made because the target machine actively refused it. (127.0.0.1:18443)");
        var errorDuringSwitch = false;
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                if (!failsAfterLoad)
                {
                    // The service of the profile left stops: what was sent to it fails.
                    check.SetException(refused);
                    origin.SetException(refused);
                    errorDuringSwitch = main.Overview.HasError || repositories.HasError;
                }

                await call.Arg<Func<Task>>()();
                if (failsAfterLoad)
                {
                    check.SetException(refused);
                    origin.SetException(refused);
                }

                return new ProfileSwitchResult(true, null);
            });

        await main.SwitchProfileAsync(second);

        errorDuringSwitch.Should().BeFalse();
        main.Overview.HasError.Should().BeFalse();
        repositories.HasError.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a switch that changed nothing shows the repositories of the profile again: the service of the profile
    /// still runs, and what the window forgot when the switch began is asked once more.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Refused_Switch_Shows_The_Repositories_Again()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(TestData.Status());
        _api.GetLinksAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkDto>());
        _api.GetLinkStatusAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkState>());
        _api.GetRepositoriesAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Repositories("app", ("app", true)));
        var repositories = new RepositoriesViewModel(TestTexts.Russian, _api, Substitute.For<IDialogService>());
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher, repositories: repositories);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        await main.InitializeAsync();
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(new ProfileSwitchResult(false, "not ours", Changed: false));

        await main.SwitchProfileAsync(second);

        (await WaitUntilAsync(() => repositories.ActiveName == "app")).Should().BeTrue();
        repositories.Selected!.Name.Should().Be("app");
    }

    /// <summary>
    /// Verifies that after a switch the repository of the new profile is shown as soon as its service answers, without
    /// waiting for the Origin, and that nothing the Origin of the profile left offered stays in the list.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Switch_Shows_The_Repository_Of_The_New_Profile_Before_The_Origin_Answers()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(TestData.Status());
        _api.GetLinksAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkDto>());
        _api.GetLinkStatusAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkState>());
        var repositories = new RepositoriesViewModel(TestTexts.Russian, _api, Substitute.For<IDialogService>());
        repositories.Configure(NodeRole.Workstation);
        _api.GetRepositoriesAsync(true, Arg.Any<CancellationToken>()).Returns(
            Task.FromResult(Repositories("old", ("old", true), ("offered-there", false))),
            new TaskCompletionSource<RepositoryListDto>().Task);
        _api.GetRepositoriesAsync(false, Arg.Any<CancellationToken>()).Returns(Repositories("new", ("new", true)));
        await repositories.LoadAsync();
        var switcher = Substitute.For<IProfileSwitcher>();
        var main = Create(switcher, repositories: repositories);
        var first = new ProfileInfo("aaaa0001", "Main", ProfileColor.Blue, DateTimeOffset.UnixEpoch, _root);
        var second = new ProfileInfo("aaaa0002", "Work", ProfileColor.Green, DateTimeOffset.UnixEpoch, Path.Combine(_root, "work"));
        main.ActiveProfile = first;
        switcher.SwitchAsync(first, second, Arg.Any<Func<Task>>(), Arg.Any<IProgress<ProfileSwitchProgress>>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await call.Arg<Func<Task>>()();
                return new ProfileSwitchResult(true, null);
            });

        await main.SwitchProfileAsync(second);

        repositories.ActiveName.Should().Be("new");
        repositories.Items.Select(item => item.Name).Should().Equal("new");
        repositories.Selected!.Name.Should().Be("new");
    }

    /// <summary>
    /// Verifies that the reason the role is locked follows a change of the language: the page tells that its texts changed,
    /// all at once or this one.
    /// </summary>
    [Fact]
    public void Role_Lock_Reason_Follows_The_Language()
    {
        var localizer = new Localizer(LanguageCatalog.LoadEmbedded(), "ru");
        var main = Create(localizer: localizer);
        main.RoleAndNodes.LockRole(true);
        using var monitor = main.RoleAndNodes.Monitor();

        localizer.SetLanguage("en");

        main.RoleAndNodes.RoleLockedReason.Should().Be(TestTexts.English.Get("Profile.RoleLocked"));
        monitor.Should().Raise(nameof(INotifyPropertyChanged.PropertyChanged))
            .WithArgs<PropertyChangedEventArgs>(args => string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == nameof(RoleAndNodesViewModel.RoleLockedReason));
    }

    /// <summary>
    /// Verifies that a Relay hides synchronization and branches and selects the overview.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Relay_Hides_Sync_And_Branches()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Relay));
        var main = Create();

        await main.InitializeAsync();

        main.IsSetupVisible.Should().BeFalse();
        main.Tabs.Single(tab => tab.Key == TabKey.Sync).IsAvailable.Should().BeFalse();
        main.Tabs.Single(tab => tab.Key == TabKey.Branches).IsAvailable.Should().BeFalse();
        main.SelectedTab!.Key.Should().Be(TabKey.Overview);
        main.CurrentPage.Should().BeSameAs(main.Overview);
        await _controller.Received(1).EnsureRunningAsync(Arg.Any<CancellationToken>());
        await _events.Received(1).ConnectAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that the start waits for the data of the page on screen, so the window never opens on an empty overview,
    /// and that the page is asked for its data only once.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Start_Waits_For_The_Overview_Data()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetLinksAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkDto>());
        _api.GetLinkStatusAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<LinkState>());
        var summary = new TaskCompletionSource<NodeSyncStatus>();
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(summary.Task);
        var main = Create();

        var start = main.InitializeAsync();
        await Task.Yield();
        start.IsCompleted.Should().BeFalse("the overview still waits for its data");

        summary.SetResult(TestData.Status());
        await start;

        main.CurrentPage.Should().BeSameAs(main.Overview);
        main.Overview.NodeName.Should().Contain("node-1");
        await _api.Received(1).GetStateSummaryAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that the start does not wait for the check of the links, which goes over the network: the overview shows
    /// the links at once and their state when the check answers.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Start_Does_Not_Wait_For_The_Check_Of_The_Links()
    {
        var link = TestData.Link("relay", "relay-1", NodeRole.Relay, "203.0.113.4");
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(TestData.Status());
        _api.GetLinksAsync(Arg.Any<CancellationToken>()).Returns(new[] { link });
        var check = new TaskCompletionSource<IReadOnlyList<LinkState>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _api.GetLinkStatusAsync(Arg.Any<CancellationToken>()).Returns(check.Task);
        var main = Create();

        var start = main.InitializeAsync();
        (await Task.WhenAny(start, Task.Delay(TimeSpan.FromSeconds(10)))).Should().BeSameAs(start, "the start does not wait for the network");
        main.Overview.Links.Should().ContainSingle().Which.IsOnline.Should().BeFalse("the check has not answered yet");

        check.SetResult(new[] { TestData.State(link, LinkStatus.Ready) });

        (await WaitUntilAsync(() => main.Overview.Links.Single().IsOnline)).Should().BeTrue("the state is shown when the check answers");
    }

    /// <summary>
    /// Verifies that the window listens to the live events before the first page asks for its data, so what the service
    /// tells meanwhile (the end of the look at the working tree, the state of a link) is not lost.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Start_Listens_To_Events_Before_The_First_Page_Loads()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        var listening = false;
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            listening = _events.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(INodeEventStream.ConnectAsync));
            return Task.FromResult(TestData.Status());
        });
        var main = Create();

        await main.InitializeAsync();

        listening.Should().BeTrue("the events were connected before the overview asked for its data");
    }

    /// <summary>
    /// Verifies that the overview of the start, made before the node looked at its working tree, shows no missing sync
    /// base, and that the end of the look brings the full summary.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task End_Of_The_Look_At_The_Working_Tree_Completes_The_Overview()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(
            TestData.Status() with { SyncBase = SyncBaseStatus.NotChecked, IsPreliminary = true },
            TestData.Status() with { SyncBase = SyncBaseStatus.NotReady("no commit", canCreateManual: false) });
        var main = Create();
        await main.InitializeAsync();
        main.Overview.Problems.Should().BeEmpty("the sync base has not been looked at yet");

        _events.StateCaptured += Raise.Event<EventHandler<StateCapturedEvent>>(new object(), new StateCapturedEvent(DateTimeOffset.UtcNow));

        (await WaitUntilAsync(() => main.Overview.Problems.Count > 0)).Should().BeTrue("the full summary tells the sync base is missing");
        await _api.Received(2).GetStateSummaryAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that a look the node made by itself (it watches the working tree) shows the changed files on the
    /// Synchronization tab from the captured state, without asking the node to look again: that look would be told as
    /// captured too, and the tab would ask forever. Another tab in view leaves the reading until the tab is opened.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task A_Captured_State_Shows_The_Changes_Without_Another_Look()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetStateAsync(Arg.Any<CancellationToken>()).Returns(TestData.Status());
        _api.GetStateSummaryAsync(Arg.Any<CancellationToken>()).Returns(TestData.Status());
        _api.GetUnsentCommitsAsync(Arg.Any<CancellationToken>()).Returns(TestData.UnsentCommits());
        var main = Create();
        await main.InitializeAsync();
        main.SelectedTab = main.Tabs.Single(tab => tab.Key == TabKey.Sync);
        await main.Sync.EnsureLoadedAsync();
        _api.ClearReceivedCalls();

        RaiseStateCaptured();

        (await WaitUntilAsync(() => SummaryRequests() > 0)).Should().BeTrue("the tab on screen reads the captured state");
        await main.Sync.EnsureLoadedAsync();
        await _api.DidNotReceive().GetStateAsync(Arg.Any<CancellationToken>());

        main.SelectedTab = main.Tabs.Single(tab => tab.Key == TabKey.Overview);
        await main.Sync.EnsureLoadedAsync();
        _api.ClearReceivedCalls();

        RaiseStateCaptured();
        (await WaitUntilAsync(() => !main.Sync.IsCurrent)).Should().BeTrue("the tab out of view is marked as outdated");
        await _api.DidNotReceive().GetStateAsync(Arg.Any<CancellationToken>());

        await main.Sync.EnsureLoadedAsync();
        await _api.Received(1).GetStateAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Tells the view model that the node has looked at its working tree.
    /// </summary>
    private void RaiseStateCaptured()
        => _events.StateCaptured += Raise.Event<EventHandler<StateCapturedEvent>>(new object(), new StateCapturedEvent(DateTimeOffset.UtcNow));

    /// <summary>
    /// Counts the requests of the summary of the state since the calls were last cleared.
    /// </summary>
    /// <returns>The number of requests.</returns>
    private int SummaryRequests()
        => _api.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IServiceApiClient.GetStateSummaryAsync));

    /// <summary>
    /// Verifies that without a configuration file the setup is shown and no service is started.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Missing_Config_Shows_Setup()
    {
        File.Delete(_configPath);
        var main = Create();

        await main.InitializeAsync();

        main.IsSetupVisible.Should().BeTrue();
        main.Setup.NodeId.Should().NotBeNullOrEmpty();
        await _controller.DidNotReceive().EnsureRunningAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that a configuration rejected by the service opens the setup with the service message.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Rejected_Config_Shows_Setup_With_Error()
    {
        _controller.EnsureRunningAsync(Arg.Any<CancellationToken>()).Returns(new ServiceStartResult(ServiceStartOutcome.Failed, "Invalid configuration: Chain[0] ...", 2));
        var main = Create();

        await main.InitializeAsync();

        main.IsSetupVisible.Should().BeTrue();
        main.Setup.Error.Should().Contain("Chain[0]");
        main.Setup.NodeId.Should().Be("node-1");
        main.Setup.SelectedRole.Should().Be(NodeRole.Relay);
    }

    /// <summary>
    /// Verifies that completing the setup starts the service and shows the tabs.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Completed_Setup_Starts_Service()
    {
        File.Delete(_configPath);
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Relay));
        var main = Create();
        await main.InitializeAsync();

        main.Setup.SelectedRole = NodeRole.Relay;
        await main.Setup.SaveCommand.ExecuteAsync(null);

        await Eventually.WaitUntilAsync(() => !main.IsSetupVisible && main.SelectedTab is not null);
        File.Exists(_configPath).Should().BeTrue();
        await _controller.Received(1).EnsureRunningAsync(Arg.Any<CancellationToken>());
        main.Tabs.Single(tab => tab.Key == TabKey.Sync).IsAvailable.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that the page area shows the start in progress while the service starts after the setup, and stops
    /// showing it once the configuration has been read.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Service_Start_After_Setup_Is_Shown_As_Starting()
    {
        File.Delete(_configPath);
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Relay));
        var start = new TaskCompletionSource<ServiceStartResult>();
        _controller.EnsureRunningAsync(Arg.Any<CancellationToken>()).Returns(start.Task);
        var main = Create();
        await main.InitializeAsync();

        main.Setup.SelectedRole = NodeRole.Relay;
        await main.Setup.SaveCommand.ExecuteAsync(null);

        await Eventually.WaitUntilAsync(() => !main.IsSetupVisible && main.IsStarting);
        start.SetResult(new ServiceStartResult(ServiceStartOutcome.Started, "started"));
        await Eventually.WaitUntilAsync(() => main.SelectedTab is not null);
        main.IsStarting.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a configuration rejected at the start does not leave the start shown as in progress.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Rejected_Config_Ends_Starting()
    {
        _controller.EnsureRunningAsync(Arg.Any<CancellationToken>()).Returns(new ServiceStartResult(ServiceStartOutcome.Failed, "Invalid configuration: Chain[0] ...", 2));
        var main = Create();

        await main.InitializeAsync();

        main.IsSetupVisible.Should().BeTrue();
        main.IsStarting.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that saving a new role restarts the service and adapts the tabs to the new role.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Role_Change_Restarts_Service()
    {
        var role = NodeRole.Workstation;
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(_ => TestData.Config(role));
        _api.SetRoleAsync(Arg.Any<SetRoleRequest>(), Arg.Any<CancellationToken>()).Returns(new RoleChangeResult(true, true, "saved"));
        _controller.RestartAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            role = NodeRole.Relay;
            return new ServiceStartResult(ServiceStartOutcome.Started, "restarted");
        });
        var main = Create();
        await main.InitializeAsync();
        main.Tabs.Single(tab => tab.Key == TabKey.Sync).IsAvailable.Should().BeTrue();

        main.RoleAndNodes.SelectedRole = NodeRole.Relay;
        await main.RoleAndNodes.ApplyRoleCommand.ExecuteAsync(null);

        await Eventually.WaitUntilAsync(() => !main.Tabs.Single(tab => tab.Key == TabKey.Sync).IsAvailable);
        await _controller.Received(1).RestartAsync(Arg.Any<CancellationToken>());
        await Eventually.WaitUntilAsync(() => main.RoleAndNodes.InfoMessage == "Роль применена: сервис перезапущен.");
    }

    /// <summary>
    /// Verifies that a failed link event updates the tunnel page and marks the tab.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Link_Event_Updates_Pages_And_Marks_Tunnel()
    {
        var link = TestData.Link("relay", "relay-1", NodeRole.Relay, "203.0.113.4");
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        _api.GetLinksAsync(Arg.Any<CancellationToken>()).Returns(new[] { link });
        _api.GetLinkStatusAsync(Arg.Any<CancellationToken>()).Returns(new[] { TestData.State(link, LinkStatus.Ready) });
        var main = Create();
        await main.InitializeAsync();
        await main.Tunnel.RefreshAsync();

        _events.LinkStateChanged += Raise.Event<EventHandler<LinkStateChangedEvent>>(new object(), new LinkStateChangedEvent(TestData.State(link, LinkStatus.Failed)));

        main.Tunnel.Links.Single().IsOffline.Should().BeTrue();
        main.Tabs.Single(tab => tab.Key == TabKey.Tunnel).HasAttention.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that failed diagnostics are routed to the diagnostics page and the overview problems.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Diagnostics_Event_Is_Routed()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Origin));
        var main = Create();
        await main.InitializeAsync();

        var run = new DiagnosticsEvent(NodeRole.Origin, new[] { new DiagnosticResult("GitInstalled", false, "git not found", "install git") }, DateTimeOffset.UtcNow);
        _events.DiagnosticsCompleted += Raise.Event<EventHandler<DiagnosticsEvent>>(new object(), run);

        main.Diagnostics.Results.Should().ContainSingle().Which.CanFix.Should().BeFalse();
        main.Overview.Problems.Should().Contain(problem => problem.Target == TabKey.Diagnostics);
        main.Tabs.Single(tab => tab.Key == TabKey.Diagnostics).HasAttention.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that selecting a tab clears its attention mark.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Selecting_Tab_Clears_Attention()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(TestData.Config(NodeRole.Workstation));
        var main = Create();
        await main.InitializeAsync();
        var diagnostics = main.Tabs.Single(tab => tab.Key == TabKey.Diagnostics);
        diagnostics.HasAttention = true;

        main.SelectTabCommand.Execute(diagnostics);

        main.SelectedTab.Should().BeSameAs(diagnostics);
        diagnostics.IsSelected.Should().BeTrue();
        diagnostics.HasAttention.Should().BeFalse();
    }

    /// <summary>
    /// Verifies that refreshing retries initialization when the service was down at startup.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task Refresh_Retries_Initialization_After_Startup_Failure()
    {
        _api.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(
            _ => Task.FromException<NodeConfigurationDto>(new HttpRequestException("service down")),
            _ => Task.FromResult(TestData.Config(NodeRole.Relay)));
        var main = Create();

        await main.InitializeAsync();
        main.ConnectionText.Should().Contain("service down");
        await _events.DidNotReceive().ConnectAsync(Arg.Any<CancellationToken>());

        await main.RefreshCommand.ExecuteAsync(null);

        main.NodeTitle.Should().Contain("Relay");
        main.Tabs.Single(tab => tab.Key == TabKey.Sync).IsAvailable.Should().BeFalse();
        await _events.Received(1).ConnectAsync(Arg.Any<CancellationToken>());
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
    /// Waits until a condition holds, for a work that goes on in the background.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns><see langword="true"/> when the condition held within ten seconds.</returns>
    private static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        const int ATTEMPTS = 200;

        for (var attempt = 0; attempt < ATTEMPTS && !condition(); attempt++)
        {
            await Task.Delay(50);
        }

        return condition();
    }

    /// <summary>
    /// Creates the view model under test.
    /// </summary>
    /// <returns>The view model.</returns>
    /// <param name="profiles">Switches the Workstation profiles, or <see langword="null"/> without profiles.</param>
    /// <param name="cards">The cards of the profiles, or <see langword="null"/> without them.</param>
    /// <param name="localizer">The texts of the window and of its pages; <see langword="null"/> takes the Russian ones of the
    /// tests.</param>
    /// <param name="repositories">The switcher of the repositories, or <see langword="null"/> without it.</param>
    private MainViewModel Create(IProfileSwitcher? profiles = null, ProfilesViewModel? cards = null, ILocalizer? localizer = null, RepositoriesViewModel? repositories = null)
    {
        var dialogs = Substitute.For<IDialogService>();
        var texts = localizer ?? TestTexts.Russian;
        return new MainViewModel(
            texts,
            _api,
            _events,
            new ImmediateUiDispatcher(),
            new RoleAdapter(),
            _controller,
            new SetupViewModel(TestTexts.Russian, _configPath, dialogs),
            new OverviewViewModel(TestTexts.Russian, _api),
            new RoleAndNodesViewModel(texts, _api, dialogs),
            new SyncViewModel(TestTexts.Russian, _api, dialogs),
            new TunnelViewModel(TestTexts.Russian, _api),
            new DiagnosticsViewModel(TestTexts.Russian, _api, dialogs),
            new BranchViewModel(TestTexts.Russian, _api, dialogs),
            new LogsViewModel(TestTexts.Russian, _api, dialogs),
            new SettingsViewModel(TestTexts.Russian, new LanguageViewModel(TestTexts.Russian, new FakeLanguageService()), _api, dialogs),
            repositories: repositories,
            profileSwitcher: profiles,
            profiles: cards);
    }

    /// <summary>
    /// Builds the answer of a Workstation about its repositories.
    /// </summary>
    /// <param name="active">The repository the node works with.</param>
    /// <param name="repositories">The repositories: their names and whether the node keeps them.</param>
    /// <returns>The answer.</returns>
    private static RepositoryListDto Repositories(string active, params (string Name, bool IsLocal)[] repositories)
        => new(
            NodeRole.Workstation,
            active,
            null,
            repositories.Select(repository => new RepositoryDto(repository.Name, repository.IsLocal ? "/src/" + repository.Name : null, repository.Name == active, repository.IsLocal, true)).ToArray(),
            null);
}

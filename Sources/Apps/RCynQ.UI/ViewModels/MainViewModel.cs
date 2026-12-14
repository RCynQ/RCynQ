using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Core.Events;
using RCynQ.Localization;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Api;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Dispatching;
using RCynQ.UI.Services.Events;
using RCynQ.UI.Services.Hosting;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.Services.Reset;
using RCynQ.UI.ViewModels.Formatting;
using RCynQ.UI.ViewModels.Navigation;
using RCynQ.UI.ViewModels.Pages;
using RCynQ.UI.ViewModels.Profiles;
using RCynQ.UI.ViewModels.Repositories;
using RCynQ.UI.ViewModels.Setup;

namespace RCynQ.UI.ViewModels;

/// <summary>
/// The main window: starts the local service, runs the first-run setup, adapts the tabs to the role and routes live
/// service events to the pages.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    /// <summary>The API client.</summary>
    private readonly IServiceApiClient _api;

    /// <summary>The event stream.</summary>
    private readonly INodeEventStream _events;

    /// <summary>The UI dispatcher.</summary>
    private readonly IUiDispatcher _dispatcher;

    /// <summary>The role adapter.</summary>
    private readonly RoleAdapter _roleAdapter;

    /// <summary>The service controller.</summary>
    private readonly IServiceController _controller;

    /// <summary>All tabs.</summary>
    private readonly List<NavigationItemViewModel> _allTabs;

    /// <summary>Whether the node configuration has been loaded from the service.</summary>
    private bool _initialized;

    /// <summary>Whether the live event stream went down after the pages were loaded.</summary>
    private bool _eventsLost;

    /// <summary>The data directory checked for a copied installation, or <see langword="null"/>.</summary>
    private string? _dataRoot;

    /// <summary>Produces the connection status text in the current language.</summary>
    private Func<string> _connectionText;

    /// <summary>Produces the window title in the current language.</summary>
    private Func<string> _nodeTitle = () => "RCynQ";

    /// <summary>The name of the computer the installation was copied from, or <see langword="null"/>.</summary>
    private string? _installationCopiedFrom;

    /// <summary>The service status shown in the status bar.</summary>
    private ServiceControllerStatus _serviceStatus = ServiceControllerStatus.NotStarted;

    /// <summary>The selected tab.</summary>
    [ObservableProperty]
    private NavigationItemViewModel? _selectedTab;

    /// <summary>Whether the live event stream is connected.</summary>
    [ObservableProperty]
    private bool _isConnected;

    /// <summary>Whether the first-run setup is shown instead of the tabs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetupReturnVisible))]
    private bool _isSetupVisible;

    /// <summary>Whether the service is being started or restarted, so the page area shows that work is going on.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartingShown))]
    private bool _isStarting;

    /// <summary>The problem that prevents using the service, shown once instead of per-page errors.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStartupError))]
    private string? _startupError;

    /// <summary>The active Workstation profile, or <see langword="null"/> without profiles.</summary>
    [ObservableProperty]
    private ProfileInfo? _activeProfile;

    /// <summary>Whether a switch of the profile runs, so the cards and the choice of the repository wait for it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartingShown))]
    [NotifyCanExecuteChangedFor(nameof(SelectTabCommand), nameof(RefreshCommand))]
    private bool _isSwitchingProfile;

    /// <summary>The step a switch of the profile is at, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private ProfileSwitchProgress? _switchProgress;

    /// <summary>The colour of the accent of the window: the active profile, or the one a switch goes to.</summary>
    [ObservableProperty]
    private ProfileColor? _accentColor;

    /// <summary>The profile a failed switch came from, offered to return to, or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReturnText), nameof(IsSetupReturnVisible))]
    private ProfileInfo? _returnProfile;

    /// <summary>What happened to the profiles on their own (a profile not found, data lost), or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfileNotice))]
    private string? _profileNotice;

    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>Switches the Workstation profiles, or <see langword="null"/> without profiles.</summary>
    private readonly IProfileSwitcher? _profileSwitcher;

    /// <summary>The profile a running switch goes to: the window loads for it before it becomes the active one.</summary>
    private ProfileInfo? _switchingTo;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="api">The API client.</param>
    /// <param name="events">The live event stream.</param>
    /// <param name="dispatcher">The UI dispatcher.</param>
    /// <param name="roleAdapter">The role adapter.</param>
    /// <param name="controller">The service controller.</param>
    /// <param name="setup">The first-run setup.</param>
    /// <param name="overview">The overview page.</param>
    /// <param name="roleAndNodes">The role and nodes page.</param>
    /// <param name="sync">The synchronization page.</param>
    /// <param name="tunnel">The tunnel page.</param>
    /// <param name="diagnostics">The diagnostics page.</param>
    /// <param name="branches">The branches page.</param>
    /// <param name="logs">The logs page.</param>
    /// <param name="settings">The settings page.</param>
    /// <param name="repositories">The repositories of the node; <see langword="null"/> shows no switcher.</param>
    /// <param name="updates">Tells about a new version; <see langword="null"/> shows no banner of it.</param>
    /// <param name="profileSwitcher">Switches the Workstation profiles; <see langword="null"/> without profiles.</param>
    /// <param name="profiles">The cards of the Workstation profiles; <see langword="null"/> without profiles.</param>
    public MainViewModel(
        ILocalizer localizer,
        IServiceApiClient api,
        INodeEventStream events,
        IUiDispatcher dispatcher,
        RoleAdapter roleAdapter,
        IServiceController controller,
        SetupViewModel setup,
        OverviewViewModel overview,
        RoleAndNodesViewModel roleAndNodes,
        SyncViewModel sync,
        TunnelViewModel tunnel,
        DiagnosticsViewModel diagnostics,
        BranchViewModel branches,
        LogsViewModel logs,
        SettingsViewModel settings,
        RepositoriesViewModel? repositories = null,
        UpdateViewModel? updates = null,
        IProfileSwitcher? profileSwitcher = null,
        ProfilesViewModel? profiles = null)
    {
        _profileSwitcher = profileSwitcher;
        Profiles = profiles;
        overview.Profiles = profiles;
        if (profiles is not null)
        {
            // Several profiles exist only on a Workstation: the role of the program cannot change then.
            profiles.Reloaded += (_, _) =>
            {
                roleAndNodes.LockRole(profiles.Count > 1);
                settings.LockResetForProfiles(profiles.Count > 1);
            };
            profiles.ActiveEdited += (_, edited) => ActiveProfile = edited;
        }

        Repositories = repositories;
        Updates = updates;
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _connectionText = () => _localizer.Get("Main.Connecting");
        _api = api;
        _events = events;
        _dispatcher = dispatcher;
        _roleAdapter = roleAdapter;
        _controller = controller;
        Setup = setup;
        Overview = overview;
        RoleAndNodes = roleAndNodes;
        Sync = sync;
        Tunnel = tunnel;
        Diagnostics = diagnostics;
        Branches = branches;
        Logs = logs;
        Settings = settings;

        _allTabs = new List<NavigationItemViewModel>
        {
            new(_localizer, TabKey.Overview, "Icon.Home", overview),
            new(_localizer, TabKey.RoleAndNodes, "Icon.Nodes", roleAndNodes),
            new(_localizer, TabKey.Sync, "Icon.Upload", sync),
            new(_localizer, TabKey.Tunnel, "Icon.Tunnel", tunnel),
            new(_localizer, TabKey.Diagnostics, "Icon.Stethoscope", diagnostics),
            new(_localizer, TabKey.Branches, "Icon.Branch", branches),
            new(_localizer, TabKey.Logs, "Icon.Logs", logs),
            new(_localizer, TabKey.Settings, "Icon.Settings", settings)
        };

        foreach (var tab in _allTabs)
        {
            Tabs.Add(tab);

            // An action on one page changes what other pages show; they reload when they are opened.
            var page = tab.Page;
            page.DataChanged += (_, _) => InvalidatePages(except: page);
        }

        overview.NavigationRequested += (_, key) => Navigate(key);
        roleAndNodes.RestartRequested += (_, _) => _ = RestartServiceAsync();
        setup.Completed += (_, _) => _ = CompleteSetupAsync();
        settings.ResetCompleted += (_, outcome) => _ = OnResetCompletedAsync(outcome);
        _controller.StatusChanged += (_, status) => _dispatcher.Post(() =>
        {
            _serviceStatus = status;
            OnPropertyChanged(nameof(ServiceText));
        });
        _localizer.LanguageChanged += (_, _) => _dispatcher.Post(OnLanguageChanged);
        _events.LinkStateChanged += (_, evt) => _dispatcher.Post(() => OnLinkStateChanged(evt));
        _events.PatchChanged += (_, evt) => _dispatcher.Post(() => OnPatchChanged(evt));
        _events.DiagnosticsCompleted += (_, evt) => _dispatcher.Post(() => OnDiagnosticsCompleted(evt));
        _events.ConnectionChanged += (_, connected) => _dispatcher.Post(() => SetConnected(connected));
        _events.RepositoryChanged += (_, evt) => _dispatcher.Post(() => Repositories?.ApplyEvent(evt));
        _events.LinkRoutesChanged += (_, evt) => _dispatcher.Post(() => RoleAndNodes.ApplyRoutes(evt.Routes));
        _events.JoinProgress += (_, evt) => _dispatcher.Post(() => RoleAndNodes.ApplyJoinProgress(evt));

        // The overview shows a summary of the state; the full one comes once the node has looked at its working tree. The
        // node also looks by itself whenever the working tree changed, so the list of changed files follows the edits.
        _events.StateCaptured += (_, _) => _dispatcher.Post(OnStateCaptured);
        branches.Repositories = repositories;
        if (repositories is not null)
        {
            repositories.Switched += (_, added) => OnRepositorySwitched(added);
        }
    }

    /// <summary>Gets the first-run setup.</summary>
    public SetupViewModel Setup { get; }

    /// <summary>Gets the overview page.</summary>
    public OverviewViewModel Overview { get; }

    /// <summary>Gets the role and nodes page.</summary>
    public RoleAndNodesViewModel RoleAndNodes { get; }

    /// <summary>Gets the synchronization page.</summary>
    public SyncViewModel Sync { get; }

    /// <summary>Gets the tunnel page.</summary>
    public TunnelViewModel Tunnel { get; }

    /// <summary>Gets the diagnostics page.</summary>
    public DiagnosticsViewModel Diagnostics { get; }

    /// <summary>Gets the branches page.</summary>
    public BranchViewModel Branches { get; }

    /// <summary>Gets the logs page.</summary>
    public LogsViewModel Logs { get; }

    /// <summary>Gets the settings page.</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>Gets the repositories of the node and the switcher between them, or <see langword="null"/>.</summary>
    public RepositoriesViewModel? Repositories { get; }

    /// <summary>Gets what tells about a new version of the application, or <see langword="null"/>.</summary>
    public UpdateViewModel? Updates { get; }

    /// <summary>Gets the connection status text.</summary>
    public string ConnectionText => _connectionText();

    /// <summary>Gets the service status text.</summary>
    public string ServiceText => FormatService(_serviceStatus);

    /// <summary>Gets the node title shown in the window title.</summary>
    public string NodeTitle => _nodeTitle();

    /// <summary>Gets the warning shown when the installation was copied from another computer together with its data.</summary>
    public string? InstallationWarning => _installationCopiedFrom is null ? null : _localizer.Format("Main.InstallationCopied", _installationCopiedFrom);

    /// <summary>Gets all tabs in display order; the view moves tabs that do not fit into the "…" menu.</summary>
    public ObservableCollection<NavigationItemViewModel> Tabs { get; } = new();

    /// <summary>Gets a value indicating whether a service start problem is shown.</summary>
    public bool HasStartupError => !string.IsNullOrEmpty(StartupError);

    /// <summary>Gets a value indicating whether the copied-installation warning is shown.</summary>
    public bool HasInstallationWarning => !string.IsNullOrEmpty(InstallationWarning);

    /// <summary>Gets the cards of the Workstation profiles, or <see langword="null"/> without profiles.</summary>
    public ProfilesViewModel? Profiles { get; }

    /// <summary>Gets a value indicating whether the ring of a starting service covers the page; a switch of the profile shows its own steps.</summary>
    public bool IsStartingShown => IsStarting && !IsSwitchingProfile;

    /// <summary>Gets a value indicating whether a message about the profiles is shown.</summary>
    public bool HasProfileNotice => !string.IsNullOrEmpty(ProfileNotice);

    /// <summary>Gets a value indicating whether the setup of a new profile offers the way back to the profile it came from.</summary>
    public bool IsSetupReturnVisible => IsSetupVisible && ReturnProfile is not null;

    /// <summary>Gets the text of the button that returns to the profile a failed switch came from.</summary>
    public string? ReturnText => ReturnProfile is null ? null : _localizer.Format("Profile.ReturnTo", ReturnProfile.Name);

    /// <summary>Gets the page of the selected tab.</summary>
    public PageViewModelBase? CurrentPage => SelectedTab?.Page;

    /// <summary>
    /// Starts the service (or shows the setup when there is no valid configuration), loads the configuration, adapts the
    /// tabs to the role and connects to live events.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    public async Task InitializeAsync()
    {
        if (!LocalConfigFile.IsConfigured(_controller.ConfigPath))
        {
            ShowSetup(null);
            return;
        }

        CheckProfileData();

        SetConnectionText(() => _localizer.Get("Main.StartingService"));
        IsStarting = true;
        var role = NodeRole.Workstation;
        try
        {
            var start = await _controller.EnsureRunningAsync();
            if (start.IsConfigurationError)
            {
                ShowSetup(start.Message);
                return;
            }

            IsSetupVisible = false;
            CheckInstallation();
            try
            {
                var config = await _api.GetConfigAsync();
                role = config.Role;
                if (Profiles is not null)
                {
                    Profiles.IsVisible = config.Role == NodeRole.Workstation;
                }

                SetNodeTitle(() => $"RCynQ — {config.Name} ({config.Role})");
                Branches.Configure(config.Capabilities);
                Overview.Configure(config);
                Settings.Configure(config);
                Repositories?.Configure(config.Role);
                SetConnectionText(() => start.Message);
                StartupError = null;
                _initialized = true;
            }
            catch (Exception ex) when (ex is ServiceApiException or HttpRequestException)
            {
                _initialized = false;
                SetConnectionText(start.IsRunning ? () => _localizer.Format("Main.ServiceUnreachable", _localizer.Describe(ex)) : () => start.Message);
                StartupError = ConnectionText;
            }
        }
        finally
        {
            IsStarting = false;
        }

        // The service was started or restarted: whatever the pages show belongs to the service that ran before.
        InvalidatePages(except: null);
        var tab = _roleAdapter.Apply(_allTabs, role);

        // The tab is selected without the load a selection starts: the load is awaited below instead, once.
        var ready = _initialized;
        _initialized = false;
        SelectedTab = tab;
        _initialized = ready;
        if (!_initialized)
        {
            return;
        }

        // The live events first: what the service tells while the first page loads (the state of a link, the end of the
        // look at the working tree) must reach the page, not be lost before the window listens.
        try
        {
            await _events.ConnectAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or IOException)
        {
            SetConnected(false);
        }

        // The repositories in the background, while the page loads: what this node keeps at once, what the Origin offers
        // when the link answers, which may take a while.
        _ = LoadRepositoriesAsync();

        // The page on screen is filled before this returns, so behind the splash the window gets its data and never
        // shows the empty page of a node that is still loading. A page asks there only what the service knows at once;
        // what takes the network or a walk over the working tree comes in the background.
        // A page that fails to load says so itself; the start goes on, as it did when the page loaded in the background.
        if (SelectedTab is { } current)
        {
            try
            {
                await current.Page.EnsureLoadedAsync();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Debug.WriteLine($"The first page did not load: {ex}");
            }
        }
    }

    /// <summary>
    /// Loads the repositories of the node: first what the service knows itself, so the switcher shows the current one at
    /// once, then what the Origin offers.
    /// </summary>
    /// <returns>A task that completes when both answers were shown.</returns>
    private async Task LoadRepositoriesAsync()
    {
        if (Repositories is null)
        {
            return;
        }

        await Repositories.LoadAsync(askOrigin: false);
        await Repositories.LoadAsync();
    }

    /// <summary>
    /// Selects the tab with the given key when it is visible.
    /// </summary>
    /// <param name="key">The tab key.</param>
    public void Navigate(TabKey key)
    {
        var tab = _allTabs.FirstOrDefault(item => item.Key == key && item.IsAvailable);
        if (tab is not null && !IsSwitchingProfile)
        {
            SelectedTab = tab;
        }
    }

    /// <summary>
    /// Updates selection flags and loads the page of the new tab.
    /// </summary>
    /// <param name="oldValue">The previous tab.</param>
    /// <param name="newValue">The new tab.</param>
    partial void OnSelectedTabChanged(NavigationItemViewModel? oldValue, NavigationItemViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
            newValue.HasAttention = false;
            if (_initialized)
            {
                // Loads the page the first time it is opened, or when its data went out of date; otherwise nothing is asked.
                _ = newValue.Page.EnsureLoadedAsync();
            }
        }

        OnPropertyChanged(nameof(CurrentPage));
    }

    /// <summary>
    /// Formats the service status for the status bar.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>The text.</returns>
    private string FormatService(ServiceControllerStatus status)
    {
        var text = DisplayText.Service(_localizer, status);
        return text.Length == 0 ? string.Empty : "· " + text;
    }

    /// <summary>
    /// Sets the connection status text; the text is produced again when the language changes.
    /// </summary>
    /// <param name="text">Produces the text.</param>
    private void SetConnectionText(Func<string> text)
    {
        _connectionText = text;
        OnPropertyChanged(nameof(ConnectionText));
    }

    /// <summary>
    /// Sets the window title; the title is produced again when the language changes.
    /// </summary>
    /// <param name="text">Produces the title.</param>
    private void SetNodeTitle(Func<string> text)
    {
        _nodeTitle = text;
        OnPropertyChanged(nameof(NodeTitle));
    }

    /// <summary>
    /// Puts every text on the screen into the new language: the computed texts of the window and of the pages, and the
    /// rows of the page in view, which are read again so the texts the service words follow the language too.
    /// </summary>
    private void OnLanguageChanged()
    {
        OnPropertyChanged(string.Empty);
        Setup.RefreshTexts();
        Repositories?.RefreshTexts();
        Updates?.RefreshTexts();
        foreach (var tab in _allTabs)
        {
            tab.RefreshTexts();
            tab.Page.RefreshTexts();
        }

        // The texts the service words are read again: now for the page in view, for the others when they are opened.
        InvalidatePages(except: CurrentPage);
        if (_initialized)
        {
            _ = CurrentPage?.RefreshAsync();
        }
    }

    /// <summary>
    /// Shows the state the node has just captured: the overview reads its summary, and the Synchronization tab on screen
    /// reads the changed files the node found, without asking it to look again. A tab that is not on screen reads them
    /// when it is opened.
    /// </summary>
    private void OnStateCaptured()
    {
        RefreshOrInvalidate(Overview);
        if (_initialized && ReferenceEquals(CurrentPage, Sync))
        {
            _ = Sync.ShowCapturedAsync();
        }
        else
        {
            Sync.Invalidate();
        }
    }

    /// <summary>
    /// Reloads the current page, or retries initialization (including starting the service) when it failed before.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        if (!CanRefresh())
        {
            return;
        }

        if (!_initialized || !_events.IsConnected)
        {
            await InitializeAsync();
            return;
        }

        if (CurrentPage is not null)
        {
            await CurrentPage.ReloadAsync();
        }
    }

    /// <summary>
    /// Selects a tab.
    /// </summary>
    /// <param name="tab">The tab.</param>
    [RelayCommand(CanExecute = nameof(CanSelectTab))]
    private void SelectTab(NavigationItemViewModel? tab)
    {
        if (tab is { IsAvailable: true } && CanSelectTab(tab))
        {
            SelectedTab = tab;
        }
    }

    /// <summary>
    /// Tells whether the user may go to another tab: not while the profile switches, whose steps the page on screen shows.
    /// </summary>
    /// <param name="tab">The tab.</param>
    /// <returns><see langword="true"/> when the tab may be selected.</returns>
    private bool CanSelectTab(NavigationItemViewModel? tab) => !IsSwitchingProfile;

    /// <summary>
    /// Tells whether the user may refresh: not while the profile switches, which stops and starts the service itself.
    /// </summary>
    /// <returns><see langword="true"/> when a refresh may run.</returns>
    private bool CanRefresh() => !IsSwitchingProfile;

    /// <summary>
    /// Switches to another Workstation profile: its service runs instead of the one of the active profile, and the window
    /// shows it. When the new service does not start, the window stays on the new profile, shows why and offers the way
    /// back.
    /// </summary>
    /// <param name="to">The profile to switch to.</param>
    /// <returns>A task that completes when the switch ended.</returns>
    public async Task SwitchProfileAsync(ProfileInfo to)
    {
        ArgumentNullException.ThrowIfNull(to);
        var from = ActiveProfile;
        if (_profileSwitcher is null || from is null || from.Id == to.Id || IsSwitchingProfile)
        {
            return;
        }

        Profiles?.BeginSwitch(to);
        AccentColor = to.Color;
        IsSwitchingProfile = true;
        ReturnProfile = null;
        _switchingTo = to;

        // What was sent to the service of the profile left fails when it stops: none of that is shown.
        ForgetServiceRequests();

        // A message about the profile being left does not belong to the next one; the new profile may give its own.
        var notice = ProfileNotice;
        ProfileNotice = null;
        try
        {
            var result = await _profileSwitcher.SwitchAsync(from, to, ReloadAsync, new DispatchedProgress(this), CancellationToken.None);
            if (!result.Changed || (!result.Succeeded && result.Error is null))
            {
                // Nothing was touched: the profile stays with its message, and a reason, if any, is shown.
                AccentColor = from.Color;
                ProfileNotice = notice;
                ReloadAfterRefusedSwitch();
                if (result.Error is not null)
                {
                    StartupError = result.Error;
                }

                return;
            }

            ActiveProfile = to;
            if (!result.Succeeded)
            {
                InvalidatePages(except: null);
                StartupError = result.Error;
                ReturnProfile = from;
            }
            else if (IsSetupVisible)
            {
                // A new profile opens its setup: until it is done, the way back to the profile it came from stays.
                ReturnProfile = from;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Whatever went wrong, the window stays usable: it tells why and offers the way back.
            ActiveProfile = to;
            InvalidatePages(except: null);
            StartupError = _localizer.Format("Profile.SwitchFailed", _localizer.Describe(ex));
            ReturnProfile = from;
        }
        finally
        {
            _switchingTo = null;
            IsSwitchingProfile = false;
            SwitchProgress = null;
        }
    }

    /// <summary>
    /// Forgets the requests the pages and the repositories sent to the running service, which a switch stops.
    /// </summary>
    private void ForgetServiceRequests()
    {
        foreach (var tab in _allTabs)
        {
            tab.Page.ForgetRequests();
        }

        Repositories?.Reset();
    }

    /// <summary>
    /// Loads again what a switch that changed nothing had forgotten: the service of the profile still runs.
    /// </summary>
    private void ReloadAfterRefusedSwitch()
    {
        if (!_initialized)
        {
            return;
        }

        _ = CurrentPage?.RefreshAsync();
        _ = LoadRepositoriesAsync();
    }

    /// <summary>
    /// Loads the window again for the profile that runs now.
    /// </summary>
    /// <returns>A task that completes when the window shows the new profile.</returns>
    private Task ReloadAsync()
    {
        _initialized = false;

        // The repositories shown belong to the profile left: the switcher is emptied until the new service answers.
        Repositories?.Reset();
        return InitializeAsync();
    }

    /// <summary>
    /// Returns to the profile a failed switch came from.
    /// </summary>
    /// <returns>A task that completes when the switch ended.</returns>
    [RelayCommand]
    private async Task ReturnToProfileAsync()
    {
        if (ReturnProfile is { } back)
        {
            await SwitchProfileAsync(back);
        }
    }

    /// <summary>
    /// Warns when the data of the active profile were deleted while its configuration stayed: it starts with new keys,
    /// which its neighbours do not know.
    /// </summary>
    private void CheckProfileData()
    {
        if (ActiveProfile is null || LocalConfigFile.TryLoad(_controller.ConfigPath) is not { } options)
        {
            return;
        }

        if (NodeDataPresence.IsLost(options, _controller.ConfigPath, ConfigLocations.FindPortableRoot()))
        {
            ProfileNotice = _localizer.Get("Profile.DataLost");
        }
    }

    /// <summary>
    /// Hides the message about the profiles.
    /// </summary>
    [RelayCommand]
    private void DismissProfileNotice() => ProfileNotice = null;

    /// <summary>
    /// Shows the cards of the new active profile.
    /// </summary>
    /// <param name="value">The active profile.</param>
    partial void OnActiveProfileChanged(ProfileInfo? value)
    {
        AccentColor = value?.Color;
        Profiles?.Reload(value?.Id);
    }

    /// <summary>
    /// Shows the step of a switch over the overview.
    /// </summary>
    /// <param name="value">The step.</param>
    partial void OnSwitchProgressChanged(ProfileSwitchProgress? value)
    {
        if (Profiles is not null)
        {
            Profiles.Progress = value;
        }
    }

    /// <summary>
    /// Locks the cards while a switch runs.
    /// </summary>
    /// <param name="value">Whether a switch runs.</param>
    partial void OnIsSwitchingProfileChanged(bool value) => Profiles?.SetSwitching(value);

    /// <summary>
    /// Warns when a portable installation carries the data of a node created on another computer.
    /// </summary>
    private void CheckInstallation()
    {
        var portableRoot = ConfigLocations.FindPortableRoot();
        if (portableRoot is null)
        {
            return;
        }

        var options = LocalConfigFile.TryLoad(_controller.ConfigPath) ?? new SyncBridgeOptions();
        _dataRoot = ConfigLocations.ResolveDataRoot(options, _controller.ConfigPath, portableRoot);
        var check = InstallationStamp.Check(_dataRoot, Environment.MachineName);
        _installationCopiedFrom = check.CopiedFromAnotherMachine ? check.RecordedMachineName : null;
        OnPropertyChanged(nameof(InstallationWarning));
        OnPropertyChanged(nameof(HasInstallationWarning));
    }

    /// <summary>
    /// Confirms that a copied installation is the same node moved to this computer.
    /// </summary>
    [RelayCommand]
    private void AcceptInstallation()
    {
        if (_dataRoot is not null)
        {
            InstallationStamp.Write(_dataRoot, Environment.MachineName);
        }

        _installationCopiedFrom = null;
        OnPropertyChanged(nameof(InstallationWarning));
        OnPropertyChanged(nameof(HasInstallationWarning));
    }

    /// <summary>
    /// Shows the first-run setup.
    /// </summary>
    /// <param name="error">The problem that opened the setup, or <see langword="null"/>.</param>
    private void ShowSetup(string? error)
    {
        // During a switch the window loads for the profile it goes to, which is not the active one yet.
        var profile = _switchingTo ?? ActiveProfile;
        var further = profile is not null && Profiles?.Count > 1;
        Setup.UseProfile(further ? profile!.Id : null, roleLocked: further);
        Setup.Load(LocalConfigFile.TryLoad(_controller.ConfigPath), error);
        StartupError = null;
        IsSetupVisible = true;
        SetNodeTitle(() => _localizer.Get("Main.NodeTitleSetup"));
        SetConnectionText(error is null ? () => _localizer.Get("Main.SetupNeeded") : () => _localizer.Get("Main.ConfigRejected"));
    }

    /// <summary>
    /// Starts the service with the configuration written by the setup.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    private async Task CompleteSetupAsync()
    {
        IsSetupVisible = false;
        ReturnProfile = null;
        if (_controller.IsManaged)
        {
            SetConnectionText(() => _localizer.Get("Main.RestartingService"));
            IsStarting = true;
            ServiceStartResult restart;
            try
            {
                restart = await _controller.RestartAsync();
            }
            finally
            {
                IsStarting = false;
            }

            if (restart.IsConfigurationError)
            {
                ShowSetup(restart.Message);
                return;
            }
        }

        _initialized = false;
        await InitializeAsync();
        await OfferConnectionAsync();
    }

    /// <summary>
    /// Shows the first setup after the node was reset, with what the reset did; when data of the node was left, the
    /// configuration stayed, so the node starts again and the settings tell what is left.
    /// </summary>
    /// <param name="outcome">What the reset did.</param>
    /// <returns>A task representing the operation.</returns>
    private async Task OnResetCompletedAsync(NodeResetOutcome outcome)
    {
        _initialized = false;
        if (!outcome.Report.IsComplete)
        {
            await InitializeAsync();
            return;
        }

        ShowSetup(null);
        var done = _localizer.Get("Reset.Done");
        Setup.Notice = outcome.AccessText is null ? done : done + Environment.NewLine + outcome.AccessText;
    }

    /// <summary>
    /// Opens the connect wizard after the first setup when the node has no links yet: the next thing to do is to link it.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    private async Task OfferConnectionAsync()
    {
        try
        {
            if ((await _api.GetLinksAsync()).Count > 0)
            {
                return;
            }
        }
        catch (Exception ex) when (ex is ServiceApiException or HttpRequestException)
        {
            return;
        }

        await RoleAndNodes.RefreshAsync();
        await RoleAndNodes.OpenConnectWizardAsync();
    }

    /// <summary>
    /// Restarts the service after a saved role change and adapts the tabs to the new role.
    /// </summary>
    /// <returns>A task representing the operation.</returns>
    private async Task RestartServiceAsync()
    {
        SetConnectionText(() => _localizer.Get("Main.RestartingNewConfig"));
        var result = await _controller.RestartAsync();
        if (result.Outcome == ServiceStartOutcome.NotManaged)
        {
            SetConnectionText(() => result.Message);
            RoleAndNodes.InfoMessage = _localizer.Format("Main.RoleSaved", result.Message);
            return;
        }

        if (result.IsConfigurationError)
        {
            ShowSetup(result.Message);
            return;
        }

        _initialized = false;
        await InitializeAsync();
        RoleAndNodes.InfoMessage = result.IsRunning ? _localizer.Get("Main.RoleApplied") : result.Message;
    }

    /// <summary>
    /// Routes a link state change.
    /// </summary>
    /// <param name="evt">The event.</param>
    private void OnLinkStateChanged(LinkStateChangedEvent evt)
    {
        Overview.ApplyLinkState(evt.State);
        RoleAndNodes.ApplyLinkState(evt.State);
        Tunnel.ApplyLinkState(evt.State);
        if (!evt.State.IsUsable && evt.State.Status == LinkStatus.Failed)
        {
            MarkAttention(TabKey.Tunnel);
        }
    }

    /// <summary>
    /// Routes a patch event.
    /// </summary>
    /// <param name="evt">The event.</param>
    private void OnPatchChanged(PatchEvent evt)
    {
        RefreshOrInvalidate(Sync);
        RefreshOrInvalidate(Overview);
        if (evt.Direction == PatchDirection.Incoming && evt.Status is PatchStatus.ConflictPending or PatchStatus.Failed)
        {
            MarkAttention(TabKey.Sync);
        }
    }

    /// <summary>
    /// Routes a diagnostics event.
    /// </summary>
    /// <param name="evt">The event.</param>
    private void OnDiagnosticsCompleted(DiagnosticsEvent evt)
    {
        Diagnostics.ApplyDiagnostics(evt);
        Overview.ApplyDiagnostics(evt);
        if (!evt.AllPassed)
        {
            MarkAttention(TabKey.Diagnostics);
        }
    }

    /// <summary>
    /// Marks a tab that is not selected.
    /// </summary>
    /// <param name="key">The tab key.</param>
    private void MarkAttention(TabKey key)
    {
        var tab = _allTabs.First(item => item.Key == key);
        if (!tab.IsSelected)
        {
            tab.HasAttention = true;
        }
    }

    /// <summary>
    /// Shows the repository the node switched to: everything the pages hold belongs to the previous one.
    /// </summary>
    /// <param name="added">Whether the repository was just added to this computer, so its current version is still to be pulled.</param>
    private void OnRepositorySwitched(bool added)
    {
        InvalidatePages(except: null);
        if (added && Branches.CanPull)
        {
            // A repository that is not on this computer yet is brought by a Pull into its empty folder.
            Navigate(TabKey.Branches);
            _ = Branches.PullCommand.ExecuteAsync(null);
            return;
        }

        if (_initialized)
        {
            _ = CurrentPage?.RefreshAsync();
        }
    }

    /// <summary>
    /// Reloads a page in the background when it is on screen; otherwise marks it to be reloaded when it is opened.
    /// </summary>
    /// <param name="page">The page whose data changed.</param>
    private void RefreshOrInvalidate(PageViewModelBase page)
    {
        if (_initialized && ReferenceEquals(CurrentPage, page))
        {
            _ = page.RefreshAsync();
        }
        else
        {
            page.Invalidate();
        }
    }

    /// <summary>
    /// Marks the pages to be reloaded when they are opened.
    /// </summary>
    /// <param name="except">The page to leave as it is, or <see langword="null"/> for none.</param>
    private void InvalidatePages(PageViewModelBase? except)
    {
        foreach (var tab in _allTabs)
        {
            if (!ReferenceEquals(tab.Page, except))
            {
                tab.Page.Invalidate();
            }
        }
    }

    /// <summary>
    /// Updates the connection state.
    /// </summary>
    /// <param name="connected">Whether the event stream is connected.</param>
    private void SetConnected(bool connected)
    {
        // Events were missed while the stream was down, so nothing the pages show can be trusted any more.
        if (connected && _eventsLost && _initialized && !IsSwitchingProfile)
        {
            InvalidatePages(except: CurrentPage);
            _ = CurrentPage?.RefreshAsync();
        }

        _eventsLost = !connected && _initialized;
        IsConnected = connected;
        SetConnectionText(connected ? () => _localizer.Get("Main.Connected") : () => _localizer.Get("Main.EventsReconnecting"));
    }

    /// <summary>
    /// Hands the steps of a switch of the profile to the window on its thread, as they come.
    /// </summary>
    private sealed class DispatchedProgress : IProgress<ProfileSwitchProgress>
    {
        /// <summary>The window model that shows the steps.</summary>
        private readonly MainViewModel _owner;

        /// <summary>
        /// Initializes a new instance of the <see cref="DispatchedProgress"/> class.
        /// </summary>
        /// <param name="owner">The window model that shows the steps.</param>
        public DispatchedProgress(MainViewModel owner) => _owner = owner;

        /// <inheritdoc />
        public void Report(ProfileSwitchProgress value) => _owner._dispatcher.Post(() => _owner.SwitchProgress = value);
    }
}

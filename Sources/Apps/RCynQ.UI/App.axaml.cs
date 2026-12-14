using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Enums;
using RCynQ.Git.Processes;
using RCynQ.Localization;
using RCynQ.MergeTools;
using RCynQ.Ssh.Server;
using RCynQ.UI.Localization;
using RCynQ.UI.Services.About;
using RCynQ.UI.Services.Api;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Connection;
using RCynQ.UI.Services.Dialogs;
using RCynQ.UI.Services.Dispatching;
using RCynQ.UI.Services.Events;
using RCynQ.UI.Services.Hosting;
using RCynQ.UI.Services.Localization;
using RCynQ.UI.Services.Merging;
using RCynQ.UI.Services.Profiles;
using RCynQ.UI.Services.Reset;
using RCynQ.UI.Services.Shell;
using RCynQ.UI.Services.Updates;
using RCynQ.UI.ViewModels;
using RCynQ.UI.ViewModels.Dialogs;
using RCynQ.UI.ViewModels.Navigation;
using RCynQ.UI.ViewModels.Pages;
using RCynQ.UI.ViewModels.Profiles;
using RCynQ.UI.ViewModels.Repositories;
using RCynQ.UI.ViewModels.Setup;
using RCynQ.UI.Views;
using RCynQ.UI.Views.Dialogs;

namespace RCynQ.UI;

/// <summary>
/// The Avalonia application: loads the theme, chooses the language, shows the splash screen while it composes services
/// and view models and starts the local service, then opens the main window and stops the service when the
/// application exits.
/// </summary>
public sealed class App : Application
{
    /// <summary>
    /// The maximum time the application waits for the service to stop on exit.
    /// </summary>
    private static readonly TimeSpan _exitStopTimeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// The guard that keeps one copy of the application per node, or <see langword="null"/> when nothing guards it (the
    /// previewer, the tests).
    /// </summary>
    private readonly SingleInstanceGuard? _guard;

    /// <summary>
    /// Initializes a new instance of the <see cref="App"/> class.
    /// </summary>
    /// <remarks>
    /// The application is where the user interface is put together, so the localizer is created here, before the first
    /// view is loaded, and handed to everything that words a text.
    /// </remarks>
    public App()
    {
        Localizer = new Localizer(LanguageCatalog.LoadEmbedded());
        Localization = new LocalizationSource(Localizer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="App"/> class that takes the requests of later copies to show the
    /// window.
    /// </summary>
    /// <param name="guard">The guard this copy owns.</param>
    public App(SingleInstanceGuard guard)
        : this()
    {
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
    }

    /// <summary>
    /// Gets the localizer of the user interface.
    /// </summary>
    public ILocalizer Localizer { get; }

    /// <summary>
    /// Gets the texts of the current language as a source of bindings; the views reach it through
    /// <see cref="LocExtension"/>.
    /// </summary>
    public LocalizationSource Localization { get; }

    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Nothing is the main window yet: the splash must be able to close without ending the application.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var args = desktop.Args ?? Array.Empty<string>();
            var layout = ProfileStartup.ResolveLayout(args);

            // The language is stored with the settings of the application: in the configuration folder, or next to a
            // configuration given explicitly. Reading it takes a moment, so the splash already speaks the language of the
            // user; on the first start the language of the operating system is chosen here.
            var uiSettings = new JsonUiSettingsStore(layout?.SettingsPath ?? JsonUiSettingsStore.PathFor(ServiceConnectionResolver.Resolve(args).ConfigPath));
            var language = new LanguageService(Localizer, uiSettings);
            language.Initialize();

            var splash = new SplashWindow();
            splash.Show();
            _ = StartAsync(desktop, splash, args, layout, uiSettings, language);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Prepares the application behind the splash and opens the main window when everything is ready, so the user never
    /// sees a window that is still loading.
    /// </summary>
    /// <param name="desktop">The application lifetime.</param>
    /// <param name="splash">The splash window.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="layout">Where the Workstation profiles live, or <see langword="null"/> without profiles.</param>
    /// <param name="uiSettings">The local settings of the UI.</param>
    /// <param name="language">The language service, already initialized.</param>
    /// <returns>A task that completes when the main window is shown.</returns>
    private async Task StartAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        SplashWindow splash,
        IReadOnlyList<string> args,
        ProfileLayout? layout,
        JsonUiSettingsStore uiSettings,
        ILanguageService language)
    {
        try
        {
            // Lets the splash draw its first frame before the work below keeps the UI thread busy.
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);

            splash.ShowStep(Localizer.Get("Splash.Preparing"));

            // The profiles are loaded in the language just chosen: a profile made now gets its default name in it.
            var startup = ProfileStartup.Resolve(args, layout, Localizer, TimeProvider.System);
            var activePath = new ActiveConfigPath(startup.ConfigPath);
            var settings = ServiceConnectionResolver.Resolve(args, configPath: startup.ConfigPath) with { ActivePath = activePath };
            var tokens = new ApiTokenProvider(settings);
            var api = new ServiceApiClient(Localizer, settings, tokens);
            var events = new SignalRNodeEventStream(settings, tokens);
            var controller = Compose(args, settings, api, out var cli);
            var tray = new TrayPreferences(uiSettings);
            var feed = new HttpUpdateFeed();
            var switcher = startup.Catalog is null
                ? null
                : new ProfileSwitcher(Localizer, controller, startup.Catalog, activePath, new WorkingTreeBusyProbe(), TimeProvider.System, message => Trace.WriteLine(message));
            var (main, owner) = CreateViewModel(settings, activePath, uiSettings, language, tray, feed, api, events, controller, cli, switcher, startup.Catalog);
            main.ActiveProfile = startup.State?.Active;
            if (startup.State is { Notice: ProfileLoadNotice.ActiveMissing } state)
            {
                main.ProfileNotice = Localizer.Format("Profile.ActiveMissing", state.Active.Name);
            }

            // The service is started and the configuration is read before the window appears.
            splash.ShowStep(Localizer.Get("Splash.StartingService"));
            try
            {
                await main.InitializeAsync();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                main.StartupError = Localizer.Format("Splash.StartFailed", Localizer.Describe(ex));
            }

            splash.ShowStep(Localizer.Get("Splash.OpeningWindow"));
            var window = new MainWindow { DataContext = main, Tray = tray };
            owner.Value = window;

            // The window is drawn by now: the splash goes away without a gap.
            window.Opened += (_, _) => splash.Close();
            desktop.MainWindow = window;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // Closing the window may only hide it: the icon brings it back, and its menu is the way to end the application.
            var trayIcon = new TrayIconHost(this, Localizer, window.ShowFromTray, () => desktop.Shutdown());
            _guard?.Listen(() => Dispatcher.UIThread.Post(window.ShowFromTray));

            // A new version is told by a banner, in the settings and in the hint of the icon.
            var updates = main.Updates!;
            updates.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(UpdateViewModel.TrayToolTip) or null or "")
                {
                    trayIcon.SetToolTip(updates.TrayToolTip);
                }
            };
            updates.Start();
            desktop.Exit += (_, _) =>
            {
                updates.Dispose();
                feed.Dispose();
                trayIcon.Dispose();
                Task.Run(() => events.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(3));

                // The service started by the UI is stopped with it; it closes its tunnels and SSH forwards on shutdown.
                Task.Run(() => controller.StopAsync()).Wait(_exitStopTimeout);
                controller.Dispose();
                api.Dispose();
            };
            window.Show();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The application cannot start: say so instead of leaving a process without a window.
            var failure = new TextDialog { DataContext = new TextDialogViewModel("RCynQ", Localizer.Format("Splash.StartFailed", Localizer.Describe(ex))) };
            desktop.MainWindow = failure;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            failure.Show();
            splash.Close();
        }
    }

    /// <summary>
    /// Creates the controller that runs the local service, and locates the command line tool.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="settings">How the UI reaches the service.</param>
    /// <param name="api">The API client.</param>
    /// <param name="cli">The command that starts the command line tool, or <see langword="null"/> when it was not found.</param>
    /// <returns>The controller.</returns>
    private ServiceProcessController Compose(
        IReadOnlyList<string> args,
        ServiceConnectionSettings settings,
        IServiceApiClient api,
        out ServiceLaunchCommand? cli)
    {
        var command = ServiceExecutableLocator.Locate(AppContext.BaseDirectory, args, Environment.GetEnvironmentVariable, OperatingSystem.IsWindows());
        cli = ExecutableLocator.Locate(AppContext.BaseDirectory, "rcynq", "cli", "RCynQ.Cli", OperatingSystem.IsWindows(), Environment.GetEnvironmentVariable);
        return new ServiceProcessController(Localizer, settings, api, new SystemChildProcessLauncher(), command, cli: cli);
    }

    /// <summary>
    /// Creates the main view model with the pages, dialogs and the language selector.
    /// </summary>
    /// <param name="settings">How the UI reaches the service.</param>
    /// <param name="activePath">The configuration of the active Workstation profile.</param>
    /// <param name="uiSettings">The local settings of the UI.</param>
    /// <param name="language">The language service, already initialized.</param>
    /// <param name="tray">Whether closing the window keeps the application running.</param>
    /// <param name="feed">The list of the latest releases on the project page.</param>
    /// <param name="api">The API client.</param>
    /// <param name="events">The live event stream.</param>
    /// <param name="controller">The controller of the local service.</param>
    /// <param name="cli">The command that starts the command line tool, or <see langword="null"/>.</param>
    /// <param name="switcher">Switches the Workstation profiles, or <see langword="null"/> without profiles.</param>
    /// <param name="catalog">The Workstation profiles, or <see langword="null"/> without profiles.</param>
    /// <returns>The main view model and the holder of the window that owns the dialogs, filled when the window exists.</returns>
    private (MainViewModel Main, OwnerHolder Owner) CreateViewModel(
        ServiceConnectionSettings settings,
        IActiveConfigPath activePath,
        JsonUiSettingsStore uiSettings,
        ILanguageService language,
        ITrayPreferences tray,
        IUpdateFeed feed,
        IServiceApiClient api,
        INodeEventStream events,
        IServiceController controller,
        ServiceLaunchCommand? cli,
        IProfileSwitcher? switcher,
        IProfileCatalog? catalog)
    {
        var owner = new OwnerHolder();
        var dialogs = new AvaloniaDialogService(() => owner.Value);
        var languageSelector = new LanguageViewModel(Localizer, language, FlagImages.Load);

        // The merge tools of this machine: found once, chosen in the settings, started for a conflict.
        var processes = new SystemProcessRunner(Localizer);
        var machine = new SystemMergeToolEnvironment();
        var mergeTools = new MergeToolPreferences(new MergeToolLocator(machine, processes), uiSettings, machine);
        var launcher = new MergeToolLauncher(Localizer, new SystemMergeToolProcessStarter(Localizer), machine);
        var merges = new ExternalMergeCoordinator(Localizer, api, launcher);
        var changesView = new ChangesViewPreferences(uiSettings);
        var diffs = new ExternalDiffCoordinator(Localizer, api, launcher);

        // New versions: the list of releases on the project page, compared with the version that runs.
        var dispatcher = new AvaloniaUiDispatcher();
        var checker = new UpdateChecker(Localizer, feed, Version.Parse(AppInfo.Version), UpdateManifest.CurrentPlatform());
        var updates = new UpdateViewModel(Localizer, checker, new UpdatePreferences(uiSettings), dialogs, dispatcher);

        // The cards of the profiles switch through the window model, which exists only after them.
        MainViewModel? created = null;
        var profiles = catalog is null
            ? null
            : new ProfilesViewModel(Localizer, catalog, dialogs, new ProfileDeletion(Localizer, catalog, processes, cli), profile => created!.SwitchProfileAsync(profile));
        var main = new MainViewModel(
            Localizer,
            api,
            events,
            dispatcher,
            new RoleAdapter(),
            controller,
            new SetupViewModel(Localizer, activePath, dialogs, languageSelector, settings.ServiceUri.Port),
            new OverviewViewModel(Localizer, api),
            new RoleAndNodesViewModel(
                Localizer,
                api,
                dialogs,
                new ElevatedCliRunner(Localizer, activePath, cli),
                new LocalNodeSettings(Localizer, activePath),
                new ServerSetupService(Localizer, new SystemHostSystemSource(), new SystemElevatedProcessLauncher())),
            new SyncViewModel(Localizer, api, dialogs, uiSettings, mergeTools, merges, changesView, diffs),
            new TunnelViewModel(Localizer, api),
            new DiagnosticsViewModel(Localizer, api, dialogs),
            new BranchViewModel(Localizer, api, dialogs, uiSettings),
            new LogsViewModel(Localizer, api, dialogs),
            new SettingsViewModel(
                Localizer,
                languageSelector,
                api,
                dialogs,
                new MergeToolSettingsViewModel(Localizer, mergeTools, dialogs, changesView),
                tray,
                new NodeResetCoordinator(Localizer, api, controller, new NodeDataEraser()),
                updates),
            new RepositoriesViewModel(Localizer, api, dialogs),
            updates,
            switcher,
            profiles);
        created = main;
        return (main, owner);
    }

    /// <summary>
    /// Holds the window that owns the dialogs; the dialogs are created before the window exists.
    /// </summary>
    private sealed class OwnerHolder
    {
        /// <summary>
        /// Gets or sets the window, or <see langword="null"/> before it exists.
        /// </summary>
        public Window? Value { get; set; }
    }
}

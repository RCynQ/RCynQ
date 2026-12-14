using System.Globalization;
using RCynQ.Core.Config;
using RCynQ.Core.Config.Profiles;
using RCynQ.Localization;
using RCynQ.UI.Enums;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Hosting;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// <see cref="IProfileSwitcher"/> over the service controller: waits for an operation on the working tree, stops the
/// service, makes the new profile active, starts its service and loads the window.
/// </summary>
public sealed class ProfileSwitcher : IProfileSwitcher
{
    /// <summary>
    /// How often a running operation is checked while the switch waits for it.
    /// </summary>
    private static readonly TimeSpan _busyPollInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// The shortest switch: a faster one would flash past the eye.
    /// </summary>
    private static readonly TimeSpan _minimumDuration = TimeSpan.FromMilliseconds(400);

    /// <summary>The localizer of the texts of the steps.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The controller of the local service.</summary>
    private readonly IServiceController _controller;

    /// <summary>The profiles.</summary>
    private readonly IProfileCatalog _catalog;

    /// <summary>The configuration the application works with.</summary>
    private readonly IActiveConfigPath _activePath;

    /// <summary>Tells whether an operation holds the working tree.</summary>
    private readonly IWorkingTreeBusyProbe _probe;

    /// <summary>The clock of the waits and of the measured phases.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Receives the developer line with the duration of each phase.</summary>
    private readonly Action<string> _log;

    /// <summary>1 while a switch runs.</summary>
    private int _switching;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileSwitcher"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts of the steps.</param>
    /// <param name="controller">The controller of the local service.</param>
    /// <param name="catalog">The profiles.</param>
    /// <param name="activePath">The configuration the application works with.</param>
    /// <param name="probe">Tells whether an operation holds the working tree.</param>
    /// <param name="timeProvider">The clock of the waits and of the measured phases.</param>
    /// <param name="log">Receives the developer line with the duration of each phase.</param>
    public ProfileSwitcher(
        ILocalizer localizer,
        IServiceController controller,
        IProfileCatalog catalog,
        IActiveConfigPath activePath,
        IWorkingTreeBusyProbe probe,
        TimeProvider timeProvider,
        Action<string> log)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _activePath = activePath ?? throw new ArgumentNullException(nameof(activePath));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    /// <inheritdoc />
    public bool IsSwitching => Volatile.Read(ref _switching) == 1;

    /// <inheritdoc />
    public async Task<ProfileSwitchResult> SwitchAsync(
        ProfileInfo from,
        ProfileInfo to,
        Func<Task> reloadAsync,
        IProgress<ProfileSwitchProgress> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(reloadAsync);
        ArgumentNullException.ThrowIfNull(progress);

        if (Interlocked.Exchange(ref _switching, 1) == 1)
        {
            return new ProfileSwitchResult(false, null);
        }

        try
        {
            return await RunAsync(from, to, reloadAsync, progress, cancellationToken);
        }
        finally
        {
            Volatile.Write(ref _switching, 0);
        }
    }

    /// <summary>
    /// Runs the steps of a switch.
    /// </summary>
    /// <param name="from">The active profile.</param>
    /// <param name="to">The profile to switch to.</param>
    /// <param name="reloadAsync">Loads the window for the new profile.</param>
    /// <param name="progress">Receives the steps.</param>
    /// <param name="cancellationToken">A token to cancel the switch.</param>
    /// <returns>How the switch ended.</returns>
    private async Task<ProfileSwitchResult> RunAsync(
        ProfileInfo from,
        ProfileInfo to,
        Func<Task> reloadAsync,
        IProgress<ProfileSwitchProgress> progress,
        CancellationToken cancellationToken)
    {
        // A service started outside the application cannot be stopped from here: nothing changes, and the user is told.
        if (_controller.Status == ServiceControllerStatus.Attached && !_controller.IsManaged)
        {
            return new ProfileSwitchResult(false, _localizer.Get("Profile.SwitchNotManaged"), Changed: false);
        }

        var started = _timeProvider.GetTimestamp();
        var lockFile = LockFileOf(from);
        var waits = _probe.IsBusy(lockFile);
        var count = waits ? 4 : 3;
        var number = 0;

        // An operation on the working tree ends as it would when the repository is switched: the switch waits for it.
        var phase = _timeProvider.GetTimestamp();
        if (waits)
        {
            progress.Report(new ProfileSwitchProgress(ProfileSwitchStep.WaitingForOperation, ++number, count, _localizer.Get("Profile.Step.Waiting")));
            while (_probe.IsBusy(lockFile))
            {
                await Task.Delay(_busyPollInterval, _timeProvider, cancellationToken);
            }
        }

        var waited = _timeProvider.GetElapsedTime(phase);

        phase = _timeProvider.GetTimestamp();
        progress.Report(new ProfileSwitchProgress(ProfileSwitchStep.Stopping, ++number, count, _localizer.Format("Profile.Step.Stopping", from.Name)));
        await _controller.StopAsync(cancellationToken);
        var stopped = _timeProvider.GetElapsedTime(phase);

        _activePath.Set(to.ConfigPath);
        try
        {
            _catalog.SetActive(to.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The switch goes on; only the next start opens the profile that was active before.
            _log($"Profile switch {from.Id}->{to.Id}: the active profile was not stored: {ex.Message}");
        }

        // A new profile that is not set up yet is not started: the window opens its first setup.
        phase = _timeProvider.GetTimestamp();
        progress.Report(new ProfileSwitchProgress(ProfileSwitchStep.Starting, ++number, count, _localizer.Format("Profile.Step.Starting", to.Name)));
        var start = LocalConfigFile.IsConfigured(to.ConfigPath) ? await _controller.EnsureRunningAsync(cancellationToken) : null;
        var startedService = _timeProvider.GetElapsedTime(phase);
        var error = start is { IsRunning: false, IsConfigurationError: false } ? start.Message : null;

        phase = _timeProvider.GetTimestamp();
        if (error is null)
        {
            progress.Report(new ProfileSwitchProgress(ProfileSwitchStep.Loading, ++number, count, _localizer.Format("Profile.Step.Loading", to.Name)));
            try
            {
                await reloadAsync();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
            {
                error = _localizer.Describe(ex);
            }
        }

        var loaded = _timeProvider.GetElapsedTime(phase);

        var remaining = _minimumDuration - _timeProvider.GetElapsedTime(started);
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(remaining, _timeProvider, cancellationToken);
        }

        _log(string.Create(
            CultureInfo.InvariantCulture,
            $"Profile switch {from.Id}->{to.Id}: wait {waited.TotalMilliseconds:0} ms, stop {stopped.TotalMilliseconds:0} ms, start {startedService.TotalMilliseconds:0} ms, load {loaded.TotalMilliseconds:0} ms"));
        return new ProfileSwitchResult(error is null, error);
    }

    /// <summary>
    /// Finds the lock file of the working tree of a profile.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The path of the lock file in its data folder.</returns>
    private static string LockFileOf(ProfileInfo profile)
    {
        var options = LocalConfigFile.TryLoad(profile.ConfigPath) ?? new SyncBridgeOptions();
        return AppDataPaths.FromRoot(ConfigLocations.ResolveDataRoot(options, profile.ConfigPath, ConfigLocations.FindPortableRoot())).WorkingTreeLockPath;
    }
}

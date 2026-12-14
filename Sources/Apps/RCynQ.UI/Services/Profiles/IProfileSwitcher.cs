using RCynQ.Core.Config.Profiles;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// Switches the Workstation profile: only the active profile runs, so the switch stops the service of one profile and
/// starts the service of the other.
/// </summary>
public interface IProfileSwitcher
{
    /// <summary>
    /// Gets a value indicating whether a switch runs now.
    /// </summary>
    bool IsSwitching { get; }

    /// <summary>
    /// Switches from one profile to another.
    /// </summary>
    /// <param name="from">The active profile.</param>
    /// <param name="to">The profile to switch to.</param>
    /// <param name="reloadAsync">Loads the window for the new profile once its service runs.</param>
    /// <param name="progress">Receives the steps.</param>
    /// <param name="cancellationToken">A token to cancel the switch.</param>
    /// <returns>How the switch ended; a switch asked for while another one runs does nothing.</returns>
    Task<ProfileSwitchResult> SwitchAsync(
        ProfileInfo from,
        ProfileInfo to,
        Func<Task> reloadAsync,
        IProgress<ProfileSwitchProgress> progress,
        CancellationToken cancellationToken);
}

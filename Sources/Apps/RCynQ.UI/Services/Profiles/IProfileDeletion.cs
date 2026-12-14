using RCynQ.Core.Config.Profiles;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// Deletes an inactive Workstation profile with its node: its data, its keys and its lines in <c>authorized_keys</c>
/// that no other profile needs.
/// </summary>
public interface IProfileDeletion
{
    /// <summary>
    /// Deletes a profile.
    /// </summary>
    /// <param name="profile">The profile; it must not be the active one.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>How the deletion ended.</returns>
    Task<ProfileDeletionResult> DeleteAsync(ProfileInfo profile, CancellationToken cancellationToken);
}

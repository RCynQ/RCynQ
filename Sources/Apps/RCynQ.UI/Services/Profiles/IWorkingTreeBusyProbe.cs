namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// Tells whether an operation on the working tree runs now, by the lock file the service holds for it.
/// </summary>
public interface IWorkingTreeBusyProbe
{
    /// <summary>
    /// Tells whether another handle holds the lock file of the working tree.
    /// </summary>
    /// <param name="lockFilePath">The lock file in the data folder of the node.</param>
    /// <returns><see langword="true"/> while an operation holds it; <see langword="false"/> when it is free or missing.</returns>
    bool IsBusy(string lockFilePath);
}

using RCynQ.Core.IO;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// <see cref="IWorkingTreeBusyProbe"/> that tries to take the lock file for a moment, the way the service takes it for
/// an operation.
/// </summary>
public sealed class WorkingTreeBusyProbe : IWorkingTreeBusyProbe
{
    /// <inheritdoc />
    public bool IsBusy(string lockFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lockFilePath);

        try
        {
            using var probe = new FileStream(lockFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.None);
            return false;
        }
        catch (IOException ex) when (FileLockErrors.IsHeldByAnotherProcess(ex))
        {
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A missing file or folder means no operation runs; nothing else is worth waiting for.
            return false;
        }
    }
}

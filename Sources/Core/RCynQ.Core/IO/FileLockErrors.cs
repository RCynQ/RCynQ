namespace RCynQ.Core.IO;

/// <summary>
/// Tells a file held by another handle from other failures of opening it, the way each platform reports it.
/// </summary>
public static class FileLockErrors
{
    /// <summary>
    /// Checks whether opening a file failed only because another handle holds it for exclusive use.
    /// </summary>
    /// <param name="exception">The failure of opening the file.</param>
    /// <returns><see langword="true"/> for a sharing or lock violation; <see langword="false"/> for any other failure.</returns>
    public static bool IsHeldByAnotherProcess(IOException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is FileNotFoundException or DirectoryNotFoundException or PathTooLongException or DriveNotFoundException)
        {
            return false;
        }

        // Windows reports the Win32 error in the low word; on Unix .NET holds the file with flock and reports the errno
        // of a lock that is taken, EWOULDBLOCK, whose number differs between Linux and the BSDs.
        const int ERROR_SHARING_VIOLATION = 32;
        const int ERROR_LOCK_VIOLATION = 33;
        const int EWOULDBLOCK_LINUX = 11;
        const int EWOULDBLOCK_BSD = 35;
        return OperatingSystem.IsWindows()
            ? (exception.HResult & 0xFFFF) is ERROR_SHARING_VIOLATION or ERROR_LOCK_VIOLATION
            : exception.HResult == (OperatingSystem.IsLinux() ? EWOULDBLOCK_LINUX : EWOULDBLOCK_BSD);
    }
}

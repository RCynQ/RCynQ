namespace RCynQ.Core.IO;

/// <summary>
/// Compares paths of files the way the file system of the platform does.
/// </summary>
public static class FilePaths
{
    /// <summary>
    /// Gets how names of files are compared: without regard to case on Windows and macOS, exactly elsewhere.
    /// </summary>
    public static StringComparison Comparison { get; } =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>
    /// Tells whether two paths name the same file.
    /// </summary>
    /// <param name="first">The first path, full or relative to the current folder.</param>
    /// <param name="second">The second path, full or relative to the current folder.</param>
    /// <returns><see langword="true"/> for the same file.</returns>
    public static bool Same(string first, string second)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(first);
        ArgumentException.ThrowIfNullOrWhiteSpace(second);

        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), Comparison);
    }
}

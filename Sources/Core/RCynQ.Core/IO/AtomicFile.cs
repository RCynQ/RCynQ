namespace RCynQ.Core.IO;

/// <summary>
/// Writes small text files so that a reader sees either the old contents or the new ones, never half of a file.
/// </summary>
public static class AtomicFile
{
    /// <summary>
    /// Writes the text to a temporary file in the same folder and moves it over the target.
    /// </summary>
    /// <param name="path">The file to write; its folder is created when missing.</param>
    /// <param name="contents">The text.</param>
    public static void WriteAllText(string path, string contents)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(contents);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            File.WriteAllText(temp, contents);
            File.Move(temp, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }
}

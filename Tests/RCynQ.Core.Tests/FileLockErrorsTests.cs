using FluentAssertions;
using RCynQ.Core.IO;

namespace RCynQ.Core.Tests;

/// <summary>
/// Tests of <see cref="FileLockErrors"/>.
/// </summary>
public sealed class FileLockErrorsTests : IDisposable
{
    /// <summary>The temporary directory.</summary>
    private readonly string _directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-file-lock", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>
    /// Verifies that only a sharing or lock violation counts as a file held by someone else, as this platform reports
    /// it; any other failure is reported to the caller instead of waited on.
    /// </summary>
    [Fact]
    public void Only_A_Taken_File_Counts_As_Held_By_Another_Process()
    {
        var file = Path.Combine(_directory, "held.lock");
        using var holder = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        var taken = Record.Exception(() => new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None).Dispose());

        taken.Should().BeAssignableTo<IOException>();
        FileLockErrors.IsHeldByAnotherProcess((IOException)taken!).Should().BeTrue();
        FileLockErrors.IsHeldByAnotherProcess(new IOException("disk failure")).Should().BeFalse();
        FileLockErrors.IsHeldByAnotherProcess(new FileNotFoundException("gone")).Should().BeFalse();
        FileLockErrors.IsHeldByAnotherProcess(new DirectoryNotFoundException("gone")).Should().BeFalse();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup.
        }
    }
}

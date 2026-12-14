using FluentAssertions;
using RCynQ.UI.Services.Configuration;

namespace RCynQ.UI.Tests.Configuration;

/// <summary>
/// Tests of <see cref="ActiveConfigPath"/>: the configuration of the active Workstation profile, which a switch changes.
/// </summary>
public sealed class ActiveConfigPathTests
{
    /// <summary>
    /// Verifies that a new path is taken in full and announced once, and that the same path again changes nothing.
    /// </summary>
    [Fact]
    public void Set_Changes_The_Path_And_Tells_Once()
    {
        var path = new ActiveConfigPath(Path.Combine("a", "syncbridge.json"));
        var changes = 0;
        path.Changed += (_, _) => changes++;
        var next = Path.Combine("b", "syncbridge.json");

        path.Set(next);
        path.Set(next);

        path.ConfigPath.Should().Be(Path.GetFullPath(next));
        changes.Should().Be(1);
    }
}

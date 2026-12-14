using FluentAssertions;
using RCynQ.Core.Config;

namespace RCynQ.Core.Tests;

/// <summary>
/// Tests of <see cref="NodeDataPresence"/>: a configured node whose data folder was deleted.
/// </summary>
public sealed class NodeDataPresenceTests : IDisposable
{
    /// <summary>The temporary directory.</summary>
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rcynq-data-presence", Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>
    /// Verifies that a node with neighbours and without its database has lost its data.
    /// </summary>
    [Fact]
    public void Links_Without_Database_Are_Lost()
    {
        NodeDataPresence.IsLost(Linked(), ConfigPath, null).Should().BeTrue();
    }

    /// <summary>
    /// Verifies that a node without neighbours has nothing to lose: a new node starts without a database too.
    /// </summary>
    [Fact]
    public void No_Links_Is_Not_Lost()
    {
        NodeDataPresence.IsLost(new SyncBridgeOptions { NodeId = "ws", DataRoot = "data" }, ConfigPath, null).Should().BeFalse();
    }

    /// <summary>
    /// Verifies that a node with its database in place has not lost its data.
    /// </summary>
    [Fact]
    public void Database_In_Place_Is_Not_Lost()
    {
        var options = Linked();
        var paths = AppDataPaths.FromRoot(ConfigLocations.ResolveDataRoot(options, ConfigPath, null));
        Directory.CreateDirectory(paths.Root);
        File.WriteAllText(paths.DatabasePath, string.Empty);

        NodeDataPresence.IsLost(options, ConfigPath, null).Should().BeFalse();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup.
        }
    }

    /// <summary>Gets the configuration file the data folder is resolved against.</summary>
    private string ConfigPath => Path.Combine(_root, SyncBridgeOptions.DEFAULT_FILE_NAME);

    /// <summary>
    /// Builds the options of a node with one neighbour and a relative data folder.
    /// </summary>
    /// <returns>The options.</returns>
    private static SyncBridgeOptions Linked() => new()
    {
        NodeId = "ws",
        DataRoot = "data",
        Chain = { new ChainLinkOptions { Name = "origin" } }
    };
}

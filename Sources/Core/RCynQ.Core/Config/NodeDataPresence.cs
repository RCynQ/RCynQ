namespace RCynQ.Core.Config;

/// <summary>
/// Tells a configured node whose data folder was deleted: it starts with new keys, and its neighbours no longer know it.
/// </summary>
public static class NodeDataPresence
{
    /// <summary>
    /// Tells whether the node has neighbours in its configuration but no database in its data folder.
    /// </summary>
    /// <param name="options">The node options as read, before the storage defaults are applied.</param>
    /// <param name="configPath">The configuration file a relative data folder is resolved against.</param>
    /// <param name="portableRoot">The portable installation root, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the data of a connected node is gone.</returns>
    public static bool IsLost(SyncBridgeOptions options, string configPath, string? portableRoot)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(configPath);

        if (options.Chain.Count == 0)
        {
            return false;
        }

        var paths = AppDataPaths.FromRoot(ConfigLocations.ResolveDataRoot(options, configPath, portableRoot));
        return !File.Exists(paths.DatabasePath);
    }
}

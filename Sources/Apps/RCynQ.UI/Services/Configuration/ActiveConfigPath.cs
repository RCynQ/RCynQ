namespace RCynQ.UI.Services.Configuration;

/// <summary>
/// <see cref="IActiveConfigPath"/> that the switch of a Workstation profile sets.
/// </summary>
public sealed class ActiveConfigPath : IActiveConfigPath
{
    /// <summary>
    /// The current path.
    /// </summary>
    private volatile string _configPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="ActiveConfigPath"/> class.
    /// </summary>
    /// <param name="configPath">The configuration file the application starts with.</param>
    public ActiveConfigPath(string configPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configPath);
        _configPath = Path.GetFullPath(configPath);
    }

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public string ConfigPath => _configPath;

    /// <inheritdoc />
    public void Set(string configPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configPath);

        var full = Path.GetFullPath(configPath);
        if (string.Equals(full, _configPath, StringComparison.Ordinal))
        {
            return;
        }

        _configPath = full;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

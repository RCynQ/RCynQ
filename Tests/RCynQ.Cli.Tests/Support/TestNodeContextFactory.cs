using Microsoft.Extensions.DependencyInjection;
using RCynQ.Cli.Hosting;
using RCynQ.Core.Config;

namespace RCynQ.Cli.Tests.Support;

/// <summary>
/// <see cref="INodeContextFactory"/> that builds node contexts from test registrations instead of a configuration file.
/// </summary>
public sealed class TestNodeContextFactory : INodeContextFactory
{
    /// <summary>The test registrations, given the configuration path the command asked for.</summary>
    private readonly Action<IServiceCollection, string?> _configure;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestNodeContextFactory"/> class.
    /// </summary>
    /// <param name="configure">Registers the mocked node services.</param>
    public TestNodeContextFactory(Action<IServiceCollection> configure)
        : this((services, _) => configure(services))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TestNodeContextFactory"/> class whose services depend on the
    /// configuration, as the nodes of several profiles do.
    /// </summary>
    /// <param name="configure">Registers the mocked node services of a configuration path.</param>
    public TestNodeContextFactory(Action<IServiceCollection, string?> configure)
    {
        _configure = configure;
    }

    /// <summary>
    /// Gets the number of created contexts.
    /// </summary>
    public int Created { get; private set; }

    /// <summary>
    /// Gets the profiles the commands asked for, in order.
    /// </summary>
    public List<string?> Profiles { get; } = new();

    /// <summary>
    /// Gets the configurations opened only to be read, in order.
    /// </summary>
    public List<string> ReadOnly { get; } = new();

    /// <summary>
    /// Gets or sets what opening a configuration only to read it throws, or <see langword="null"/> to open it.
    /// </summary>
    public Exception? ReadOnlyFailure { get; set; }

    /// <inheritdoc />
    public Task<NodeContext> OpenReadOnlyAsync(string configPath, CancellationToken cancellationToken)
    {
        if (ReadOnlyFailure is not null)
        {
            throw ReadOnlyFailure;
        }

        ReadOnly.Add(configPath);
        return CreateAsync(configPath, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<NodeContext> CreateAsync(string? configPath, string? profile, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        _configure(services, configPath);
        services.AddSingleton(TestTexts.English);
        services.AddCliCommandServices();
        Created++;
        Profiles.Add(profile);
        return Task.FromResult(new NodeContext(services.BuildServiceProvider(), new SyncBridgeOptions(), configPath ?? "test.json"));
    }
}

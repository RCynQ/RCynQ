using CliFx;
using CliFx.Attributes;
using CliFx.Exceptions;
using CliFx.Infrastructure;
using RCynQ.Cli.Services;
using RCynQ.Core.Exceptions;
using RCynQ.Localization;

namespace RCynQ.Cli.Commands.Config;

/// <summary>
/// <c>rcynq config validate</c>: reports every problem of the configuration file.
/// </summary>
[Command("config validate", Description = "Validates syncbridge.json and lists every problem.")]
public sealed class ConfigValidateCommand : ICommand
{
    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>Finds the configuration of the command.</summary>
    private readonly IConfigPathResolver _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigValidateCommand"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="paths">Finds the configuration of the command.</param>
    public ConfigValidateCommand(ILocalizer localizer, IConfigPathResolver paths)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    }

    /// <summary>
    /// Gets or sets the configuration file path.
    /// </summary>
    [CommandOption("config", 'c', Description = "Path of syncbridge.json (default: RCYNQ_CONFIG or ./syncbridge.json).")]
    public string? ConfigPath { get; set; }

    /// <summary>
    /// Gets or sets the Workstation profile to work with.
    /// </summary>
    [CommandOption("profile", 'p', Description = "Name or id of the Workstation profile (default: the active profile).")]
    public string? Profile { get; set; }

    /// <inheritdoc />
    public async ValueTask ExecuteAsync(IConsole console)
    {
        string path;
        try
        {
            path = _paths.Resolve(ConfigPath, Profile);
        }
        catch (SyncBridgeException ex)
        {
            throw new CommandException(_localizer.Describe(ex), 2);
        }

        var errors = await new ConfigCommandService(_localizer).ValidateAsync(path, console.RegisterCancellationHandler());
        if (errors.Count > 0)
        {
            throw new CommandException($"{_localizer.Format("Cli.Config.Invalid", path)}{Environment.NewLine} - {string.Join(Environment.NewLine + " - ", errors)}", 2);
        }

        await console.Output.WriteLineAsync(_localizer.Format("Cli.Config.Valid", path));
    }
}

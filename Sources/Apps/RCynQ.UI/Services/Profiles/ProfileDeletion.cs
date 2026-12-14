using RCynQ.Core.Abstractions.Processes;
using RCynQ.Core.Config.Profiles;
using RCynQ.Core.Exceptions;
using RCynQ.Localization;
using RCynQ.UI.Services.Configuration;
using RCynQ.UI.Services.Hosting;

namespace RCynQ.UI.Services.Profiles;

/// <summary>
/// <see cref="IProfileDeletion"/> through <c>rcynq node reset</c>: the command line tool opens the database of the
/// inactive profile, keeps the keys other profiles share and removes the rest, without the service of the active one.
/// </summary>
public sealed class ProfileDeletion : IProfileDeletion
{
    /// <summary>
    /// How long the command line tool may take.
    /// </summary>
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(2);

    /// <summary>The localizer of the messages.</summary>
    private readonly ILocalizer _localizer;

    /// <summary>The profiles.</summary>
    private readonly IProfileCatalog _catalog;

    /// <summary>Runs the command line tool.</summary>
    private readonly IProcessRunner _runner;

    /// <summary>The command that starts the command line tool, or <see langword="null"/> when it was not found.</summary>
    private readonly ServiceLaunchCommand? _cli;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileDeletion"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the messages.</param>
    /// <param name="catalog">The profiles.</param>
    /// <param name="runner">Runs the command line tool.</param>
    /// <param name="cli">The command that starts the command line tool, or <see langword="null"/> when it was not found.</param>
    public ProfileDeletion(ILocalizer localizer, IProfileCatalog catalog, IProcessRunner runner, ServiceLaunchCommand? cli)
    {
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _cli = cli;
    }

    /// <inheritdoc />
    public async Task<ProfileDeletionResult> DeleteAsync(ProfileInfo profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        // A profile that was never set up has no node, no keys and no data: its folder is all there is.
        var nodeId = LocalConfigFile.TryLoad(profile.ConfigPath)?.NodeId;
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            try
            {
                _catalog.Remove(profile.Id);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                return new ProfileDeletionResult(false, _localizer.Format("Profile.DeleteFailed", profile.Name, _localizer.Describe(ex)));
            }

            return new ProfileDeletionResult(true, _localizer.Format("Profile.Deleted", profile.Name));
        }

        if (_cli is null)
        {
            return new ProfileDeletionResult(false, _localizer.Format("Profile.DeleteFailed", profile.Name, _localizer.Get("Profile.Delete.NoCli")));
        }

        var arguments = _cli.PrefixArguments.Concat(new[] { "node", "reset", "--profile", profile.Id, "--confirm", nodeId }).ToArray();
        ProcessResult result;
        try
        {
            result = await _runner.RunAsync(new ProcessSpec(_cli.FileName, arguments, null, null, _timeout), cancellationToken);
        }
        catch (SyncBridgeException ex)
        {
            return new ProfileDeletionResult(false, _localizer.Format("Profile.DeleteFailed", profile.Name, _localizer.Describe(ex)));
        }

        if (result.ExitCode != 0)
        {
            var said = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
            return new ProfileDeletionResult(false, _localizer.Format("Profile.DeleteFailed", profile.Name, said.Trim()));
        }

        var deleted = _localizer.Format("Profile.Deleted", profile.Name);
        return new ProfileDeletionResult(true, AccessLineOf(result.StandardOutput) is { } access ? deleted + Environment.NewLine + access : deleted);
    }

    /// <summary>
    /// Finds what the command line tool says about the lines in <c>authorized_keys</c>: removed, left because they need
    /// administrator rights, or left because the keys of another profile could not be read. The tool prints it right
    /// before its last line, which reports the reset.
    /// </summary>
    /// <param name="output">The standard output of the tool.</param>
    /// <returns>The line, or <see langword="null"/> when the output has no such line.</returns>
    private static string? AccessLineOf(string output)
    {
        var lines = output.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
        return lines.Length >= 2 ? lines[^2] : null;
    }
}

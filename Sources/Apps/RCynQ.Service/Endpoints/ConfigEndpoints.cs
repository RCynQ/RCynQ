using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RCynQ.Core.Api;
using RCynQ.Core.Config;
using RCynQ.Core.Enums;
using RCynQ.Core.Exceptions;
using RCynQ.Localization;
using RCynQ.Service.Hosting;
using RCynQ.Sync.Commits;
using RCynQ.Sync.Configuration;
using RCynQ.Sync.Configuration.Access;
using RCynQ.Sync.Configuration.Probing;

namespace RCynQ.Service.Endpoints;

/// <summary>
/// Configuration endpoints: node information, environment probe, SSH key, export, import and role change.
/// </summary>
public static class ConfigEndpoints
{
    /// <summary>
    /// Maps the configuration endpoints.
    /// </summary>
    /// <param name="app">The route builder.</param>
    /// <returns>The same route builder.</returns>
    public static IEndpointRouteBuilder MapConfigEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.CONFIG, (NodeConfig node, IActiveRepository repository, SyncBridgeOptions options, ServiceRuntimeInfo runtime, CommitAcceptance acceptance) =>
        {
            // The paths are those of the repository the node works with now.
            var current = node.WithRepository(repository.Current);
            var capabilities = RoleCapabilities.For(node.Role);
            return Results.Ok(new NodeConfigurationDto(
                node.Id, node.Name, node.Role, current.RepoPath, current.WorkdirPath, options.ListenPort, capabilities, runtime.ConfigFilePath,
                capabilities.ReceivesCommits && acceptance.IsEnabled, options.RetentionDays));
        });
        app.MapGet(ApiRoutes.CONFIG_EXPORT_PROBE, async (INodeEnvironmentProbe probe, CancellationToken cancellationToken) =>
            Results.Ok(await probe.ProbeAsync(cancellationToken)));
        app.MapPost(ApiRoutes.CONFIG_SSH_KEY, GenerateSshKeyAsync);
        app.MapPost(ApiRoutes.SSH_AUTHORIZED_KEYS, AllowPeerAccessAsync);
        app.MapDelete(ApiRoutes.SSH_AUTHORIZED_KEYS, RevokePeerAccessAsync);
        app.MapGet(ApiRoutes.CONFIG_EXPORT, ExportAsync);
        app.MapPost(ApiRoutes.CONFIG_IMPORT, ImportAsync);
        app.MapPut(ApiRoutes.CONFIG_ROLE, SetRoleAsync);
        app.MapPut(ApiRoutes.CONFIG_RETENTION, SetRetentionAsync);
        return app;
    }

    /// <summary>
    /// Handles <c>PUT /config/retention</c>: changes for how many days finished data is kept, now and in the configuration
    /// file.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="options">The node options; the daily cleanup reads the new value from them.</param>
    /// <param name="runtime">The runtime information.</param>
    /// <param name="loggers">The logger factory.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>204, or the reason the value could not be saved.</returns>
    private static async Task<IResult> SetRetentionAsync(
        RetentionRequest request,
        SyncBridgeOptions options,
        ServiceRuntimeInfo runtime,
        ILoggerFactory loggers,
        ILocalizer localizer,
        CancellationToken cancellationToken)
    {
        if (request.Days < 0)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Get("Config.RetentionDays")));
        }

        try
        {
            if (runtime.ConfigFilePath is { } path)
            {
                await ConfigurationFileEditor.UpdateAsync(
                    path,
                    section => ConfigurationFileEditor.SetProperty(section, nameof(SyncBridgeOptions.RetentionDays), request.Days),
                    cancellationToken);
            }

            options.RetentionDays = request.Days;
            loggers.CreateLogger(typeof(ConfigEndpoints)).LogInformation("Finished data is now kept for {Days} day(s); 0 keeps it", request.Days);
            return Results.NoContent();
        }
        catch (Exception ex) when (ex is ArgumentException or SyncBridgeException or IOException or UnauthorizedAccessException)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Handles <c>POST /config/ssh-key</c>.
    /// </summary>
    /// <param name="probe">The environment probe.</param>
    /// <param name="runtime">The runtime information.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>The environment report after the key exists.</returns>
    private static async Task<IResult> GenerateSshKeyAsync(INodeEnvironmentProbe probe, ServiceRuntimeInfo runtime, ILocalizer localizer, CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await probe.GenerateSshKeyAsync(runtime.ConfigFilePath, cancellationToken));
        }
        catch (Exception ex) when (ex is SyncBridgeException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Handles <c>POST /ssh/authorized-keys</c>.
    /// </summary>
    /// <param name="access">The neighbour access service.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>The access result.</returns>
    private static async Task<IResult> AllowPeerAccessAsync(PeerAccessService access, ILocalizer localizer, CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await access.ApplyAsync(cancellationToken));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Handles <c>DELETE /ssh/authorized-keys</c>: removes the lines of this node from the local <c>authorized_keys</c>
    /// before the node is reset.
    /// </summary>
    /// <param name="access">The neighbour access service.</param>
    /// <param name="loggers">The logger factory.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>What became of the lines.</returns>
    private static async Task<IResult> RevokePeerAccessAsync(PeerAccessService access, ILoggerFactory loggers, ILocalizer localizer, CancellationToken cancellationToken)
    {
        try
        {
            var result = await access.RevokeAsync(cancellationToken: cancellationToken);
            loggers.CreateLogger(typeof(ConfigEndpoints)).LogInformation(
                "Access of the neighbours revoked through the local API: {Removed} line(s) removed from {File}; administrator rights needed: {NeedsElevation}.",
                result.Removed, result.FilePath, result.NeedsElevation);
            return Results.Ok(result);
        }
        catch (Exception ex) when (ex is SyncBridgeException or IOException or UnauthorizedAccessException)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Handles <c>GET /config/export</c>.
    /// </summary>
    /// <param name="transfer">The transfer service.</param>
    /// <param name="address">The advertised addresses, the preferred one first (the query repeats <c>address</c>).</param>
    /// <param name="user">The advertised SSH user.</param>
    /// <param name="port">The advertised SSH port.</param>
    /// <param name="sshPublicKey">The SSH public key line.</param>
    /// <param name="hostKeyFingerprint">The sshd host key fingerprint.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>The exported configuration.</returns>
    private static async Task<IResult> ExportAsync(NodeConfigurationTransfer transfer, string[]? address, string? user, int? port, string? sshPublicKey, string? hostKeyFingerprint, ILocalizer localizer, CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await transfer.ExportAsync(address ?? Array.Empty<string>(), user, port ?? 22, sshPublicKey, hostKeyFingerprint, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Handles <c>POST /config/import</c>.
    /// </summary>
    /// <param name="configuration">The peer configuration.</param>
    /// <param name="transfer">The transfer service.</param>
    /// <param name="decision">
    /// What to do when a peer of the imported role is known already; without it such an import changes nothing and the
    /// answer names the decisions to choose from.
    /// </param>
    /// <param name="link">The link whose peer the imported node replaces, or <see langword="null"/>.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>The import result.</returns>
    private static async Task<IResult> ImportAsync(ExportedNodeConfiguration configuration, NodeConfigurationTransfer transfer, ImportDecision? decision, Guid? link, ILocalizer localizer, CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await transfer.ImportAsync(configuration, decision, link, cancellationToken));
        }
        catch (FormatException ex)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }

    /// <summary>
    /// Handles <c>PUT /config/role</c>.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="startNode">The running node.</param>
    /// <param name="repository">Tells which repository the node works with now.</param>
    /// <param name="runtime">The runtime information.</param>
    /// <param name="localizer">The localizer that words the answer for the client.</param>
    /// <param name="cancellationToken">The request token.</param>
    /// <returns>The role change result.</returns>
    private static async Task<IResult> SetRoleAsync(SetRoleRequest request, NodeConfig startNode, IActiveRepository repository, ServiceRuntimeInfo runtime, ILocalizer localizer, CancellationToken cancellationToken)
    {
        try
        {
            var node = startNode.WithRepository(repository.Current);
            var repo = request.Role == Core.Enums.NodeRole.Relay ? null : request.RepoPath ?? node.RepoPath;
            var workdir = request.Role == Core.Enums.NodeRole.Relay ? null : request.WorkdirPath ?? node.WorkdirPath;
            _ = new NodeConfig(node.Id, node.Name, request.Role, repo, workdir);
            await ConfigurationFileEditor.SetRoleAsync(runtime.ConfigFilePath, request.Role, request.RepoPath, request.WorkdirPath, cancellationToken);
            var restart = request.Role != node.Role || repo != node.RepoPath || workdir != node.WorkdirPath;
            return Results.Ok(new RoleChangeResult(true, restart, restart
                ? localizer.Format("Api.RoleSaved", runtime.ConfigFilePath, request.Role)
                : localizer.Get("Api.ConfigUnchanged")));
        }
        catch (Exception ex) when (ex is ArgumentException or SyncBridgeException or IOException or UnauthorizedAccessException)
        {
            return Results.BadRequest(new ErrorResponse(localizer.Describe(ex)));
        }
    }
}

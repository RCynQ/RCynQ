namespace RCynQ.Core.Api;

/// <summary>
/// The answer of <see cref="ApiRoutes.HEALTH"/>: the service runs, with which role and as which node.
/// </summary>
/// <param name="Status">Always <c>ok</c> while the service answers.</param>
/// <param name="Role">The role of the node.</param>
/// <param name="NodeId">The identifier of the node, so a client can tell the service of another Workstation profile on
/// the same port from its own; <see langword="null"/> from a service of an earlier version.</param>
public sealed record HealthResponse(string Status, string Role, string? NodeId);

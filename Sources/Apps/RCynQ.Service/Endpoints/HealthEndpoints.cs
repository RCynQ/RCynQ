using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RCynQ.Core.Api;
using RCynQ.Core.Config;

namespace RCynQ.Service.Endpoints;

/// <summary>
/// Health endpoint.
/// </summary>
public static class HealthEndpoints
{
    /// <summary>
    /// Maps <c>GET /health</c>, the only unauthenticated read endpoint. It reveals no configuration beyond the role and
    /// the identifier of the node, which its neighbours know anyway and which tells the services of two Workstation
    /// profiles on the same port apart.
    /// </summary>
    /// <param name="app">The route builder.</param>
    /// <returns>The same route builder.</returns>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiRoutes.HEALTH, (NodeConfig node) => Results.Ok(new HealthResponse("ok", node.Role.ToString(), node.Id.Value)));
        return app;
    }
}

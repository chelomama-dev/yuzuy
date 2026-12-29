using System.Security.Claims;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Heartbeats;
using Yuzuy.ServiceDefaults;

namespace Yuzuy.Api.Endpoints;

public static class HeartbeatEndpoints
{
    /// <summary>Expects a <c>/teams/{teamId}</c> group behind <see cref="TeamMembershipFilter"/>.</summary>
    public static RouteGroupBuilder MapHeartbeatEndpoints(this RouteGroupBuilder team)
    {
        team.MapGet("/heartbeats", async (
            Guid teamId,
            Guid? projectId,
            ListHeartbeatsHandler handler,
            CancellationToken ct) => Results.Ok(await handler.HandleAsync(teamId, projectId, ct)));

        team.MapPost("/heartbeats", async (
            Guid teamId,
            CreateHeartbeatRequest body,
            CreateHeartbeatHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, body, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{teamId}/heartbeats/{result.Value!.MonitorId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapGet("/heartbeats/{monitorId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid monitorId,
            GetHeartbeatHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, ct);
            if (!result.IsSuccess)
            {
                return ProblemDetailsMapper.ToHttpResult(result.Error!);
            }

            // The ping URL is a credential that writes, so a read-only token doesn't get it.
            return Results.Ok(user.CanWrite() ? result.Value : result.Value! with { PingPath = null });
        });

        team.MapPatch("/heartbeats/{monitorId:guid}", async (
            Guid teamId,
            Guid monitorId,
            UpdateHeartbeatRequest body,
            UpdateHeartbeatHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, body, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapDelete("/heartbeats/{monitorId:guid}", async (
            Guid teamId,
            Guid monitorId,
            DeleteHeartbeatHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPost("/heartbeats/{monitorId:guid}/rotate-token", async (
            Guid teamId,
            Guid monitorId,
            RotatePingTokenHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapGet("/heartbeats/{monitorId:guid}/events", async (
            Guid teamId,
            Guid monitorId,
            int? limit,
            ListHeartbeatEventsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, limit, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return team;
    }

    /// <summary>
    /// <c>POST /hb/{token}</c> when a job finishes and <c>POST /hb/{token}/fail</c> when it fails. No sign-in: the
    /// token is the credential. Not GET, because a link preview would count as a ping and hide a dead job.
    /// </summary>
    public static IEndpointRouteBuilder MapPingEndpoints(this IEndpointRouteBuilder app)
    {
        var ping = app.MapGroup($"{Extensions.PingPath}/{{token:length({PingToken.Length})}}")
            .AllowAnonymous();

        ping.MapPost("", (string token, PingHandler handler, CancellationToken ct) => PingAsync(token, false, handler, ct));
        ping.MapPost("/fail", (string token, PingHandler handler, CancellationToken ct) => PingAsync(token, true, handler, ct));
        return app;
    }

    private static async Task<IResult> PingAsync(string token, bool failed, PingHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, failed, ct);
        return result.IsSuccess ? Results.NoContent() : ProblemDetailsMapper.ToHttpResult(result.Error!);
    }
}

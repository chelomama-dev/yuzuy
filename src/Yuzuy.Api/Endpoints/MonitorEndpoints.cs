using System.Security.Claims;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Monitors;
using Yuzuy.Application.Stats;

namespace Yuzuy.Api.Endpoints;

public static class MonitorEndpoints
{
    /// <summary>Expects a <c>/teams/{teamId}</c> group behind <see cref="TeamMembershipFilter"/>.</summary>
    public static RouteGroupBuilder MapMonitorEndpoints(this RouteGroupBuilder team)
    {
        team.MapGet("/monitors", async (
            Guid teamId,
            Guid? projectId,
            string? status,
            ListMonitorsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, projectId, status, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPost("/monitors", async (
            Guid teamId,
            CreateMonitorRequest body,
            CreateMonitorHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, body, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{teamId}/monitors/{result.Value!.MonitorId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapGet("/monitors/{monitorId:guid}", async (
            Guid teamId,
            Guid monitorId,
            GetMonitorHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPatch("/monitors/{monitorId:guid}", async (
            Guid teamId,
            Guid monitorId,
            UpdateMonitorRequest body,
            UpdateMonitorHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, body, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapDelete("/monitors/{monitorId:guid}", async (
            Guid teamId,
            Guid monitorId,
            DeleteMonitorHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPost("/monitors/{monitorId:guid}/check-now", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid monitorId,
            CheckNowHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, monitorId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapGet("/monitors/{monitorId:guid}/checks", async (
            Guid teamId,
            Guid monitorId,
            int? limit,
            ListChecksHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, limit, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapGet("/monitors/{monitorId:guid}/stats", async (
            Guid teamId,
            Guid monitorId,
            int? hours,
            GetMonitorStatsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, hours, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return team;
    }
}

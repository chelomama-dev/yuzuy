using System.Security.Claims;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Incidents;

namespace Yuzuy.Api.Endpoints;

public static class IncidentEndpoints
{
    /// <summary>Expects a <c>/teams/{teamId}</c> group behind <see cref="TeamMembershipFilter"/>.</summary>
    public static RouteGroupBuilder MapIncidentEndpoints(this RouteGroupBuilder team)
    {
        team.MapGet("/incidents", async (
            Guid teamId,
            Guid? monitorId,
            string? status,
            int? limit,
            ListIncidentsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, monitorId, status, limit, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapGet("/incidents/{incidentId:guid}", async (
            Guid teamId,
            Guid incidentId,
            GetIncidentHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(teamId, incidentId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPost("/incidents/{incidentId:guid}/acknowledge", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid incidentId,
            AcknowledgeIncidentHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, incidentId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return team;
    }
}

using System.Security.Claims;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Alerts.Channels;

namespace Yuzuy.Api.Endpoints;

public static class AlertChannelEndpoints
{
    /// <summary>
    /// Expects a <c>/teams/{teamId}</c> group behind <see cref="TeamMembershipFilter"/> that only signed-in people can
    /// use: a leaked access token must not be able to send a team's alerts somewhere else. Changes need an admin.
    /// </summary>
    public static RouteGroupBuilder MapAlertChannelEndpoints(this RouteGroupBuilder team)
    {
        team.MapGet("/alert-channels", async (Guid teamId, ListAlertChannelsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(teamId, ct)));

        team.MapPost("/alert-channels", async (
            ClaimsPrincipal user,
            Guid teamId,
            CreateAlertChannelRequest body,
            CreateAlertChannelHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, body, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{teamId}/alert-channels/{result.Value!.Channel.ChannelId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapPost("/alert-channels/{channelId:guid}/test", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid channelId,
            TestAlertChannelHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, channelId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapDelete("/alert-channels/{channelId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid channelId,
            DeleteAlertChannelHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, channelId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return team;
    }
}

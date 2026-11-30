using System.Security.Claims;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Teams;

namespace Yuzuy.Api.Endpoints;

public static class TeamEndpoints
{
    public sealed record TeamNameBody(string? Name);
    public sealed record ChangeRoleBody(string? Role);
    public sealed record CreateInvitationBody(string? Email);

    public static RouteGroupBuilder MapTeamEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/teams", async (
            ClaimsPrincipal user,
            TeamNameBody body,
            CreateTeamHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), body.Name, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{result.Value!.TeamId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapGet("/teams/{teamId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            GetTeamHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapPatch("/teams/{teamId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            TeamNameBody body,
            RenameTeamHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, body.Name, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapPatch("/teams/{teamId:guid}/members/{userId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid userId,
            ChangeRoleBody body,
            ChangeMemberRoleHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, userId, body.Role, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapDelete("/teams/{teamId:guid}/members/{userId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid userId,
            RemoveMemberHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, userId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapGet("/teams/{teamId:guid}/invitations", async (
            ClaimsPrincipal user,
            Guid teamId,
            ListInvitationsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapPost("/teams/{teamId:guid}/invitations", async (
            ClaimsPrincipal user,
            Guid teamId,
            CreateInvitationBody body,
            CreateInvitationHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, body.Email, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{teamId}/invitations/{result.Value!.InvitationId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapDelete("/teams/{teamId:guid}/invitations/{invitationId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid invitationId,
            CancelInvitationHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, invitationId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapPost("/invitations/{invitationId:guid}/accept", async (
            ClaimsPrincipal user,
            Guid invitationId,
            AcceptInvitationHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), invitationId, ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        api.MapPost("/invitations/{invitationId:guid}/decline", async (
            ClaimsPrincipal user,
            Guid invitationId,
            DeclineInvitationHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), invitationId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return api;
    }
}

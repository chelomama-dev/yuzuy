using System.Security.Claims;
using Yuzuy.Api.Auth;
using Yuzuy.Application.AccessTokens;

namespace Yuzuy.Api.Endpoints;

public static class AccessTokenEndpoints
{
    /// <summary>
    /// Expects a <c>/teams/{teamId}</c> group behind <see cref="TeamMembershipFilter"/> that only signed-in people can
    /// use: a leaked token must not be able to create another one.
    /// </summary>
    public static RouteGroupBuilder MapAccessTokenEndpoints(this RouteGroupBuilder team)
    {
        team.MapGet("/access-tokens", async (
            ClaimsPrincipal user,
            Guid teamId,
            ListAccessTokensHandler handler,
            CancellationToken ct) => Results.Ok(await handler.HandleAsync(user.GetCallerIdentity(), teamId, ct)));

        team.MapPost("/access-tokens", async (
            ClaimsPrincipal user,
            Guid teamId,
            CreateAccessTokenRequest body,
            CreateAccessTokenHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, body, ct);
            return result.IsSuccess
                ? Results.Created($"/api/teams/{teamId}/access-tokens/{result.Value!.TokenId}", result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        team.MapDelete("/access-tokens/{tokenId:guid}", async (
            ClaimsPrincipal user,
            Guid teamId,
            Guid tokenId,
            RevokeAccessTokenHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetCallerIdentity(), teamId, tokenId, ct);
            return result.IsSuccess
                ? Results.NoContent()
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        });

        return team;
    }

    /// <summary><c>GET /api/token</c>: the token of the request, and the team it works on.</summary>
    public static IEndpointRouteBuilder MapCurrentAccessTokenEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/token", async (
            ClaimsPrincipal user,
            GetCurrentAccessTokenHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(user.GetAccessTokenId(), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToHttpResult(result.Error!);
        }).RequireAuthorization(AuthExtensions.AccessTokenPolicy);

        return app;
    }
}

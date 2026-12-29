using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Yuzuy.Application.AccessTokens;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Teams;

namespace Yuzuy.Api.Auth;

/// <summary><c>Authorization: Bearer yzy_…</c>: the access tokens the CLI, CI jobs and agents use.</summary>
public sealed class AccessTokenAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AccessTokenAuthenticator authenticator,
    AccessTokenLookupLimiter limiter)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AccessToken";
    private const string BearerPrefix = "Bearer ";

    private bool _tooManyRequests;

    public static bool Handles(HttpRequest request) =>
        request.Headers.Authorization.ToString()
            .StartsWith(BearerPrefix + AccessTokenSecret.Prefix, StringComparison.OrdinalIgnoreCase);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Handles(Request))
        {
            return AuthenticateResult.NoResult();
        }

        var token = Request.Headers.Authorization.ToString()[BearerPrefix.Length..].Trim();
        if (!AccessTokenSecret.IsWellFormed(token))
        {
            return AuthenticateResult.Fail("Malformed access token.");
        }

        using var lookup = await limiter.TryStartAsync(Context, token, Context.RequestAborted);
        if (lookup is null)
        {
            _tooManyRequests = true;
            return AuthenticateResult.Fail("Too many requests with access tokens.");
        }

        var grant = await authenticator.AuthenticateAsync(token, Context.RequestAborted);
        if (grant is null)
        {
            limiter.CountUnknown(Context);
            return AuthenticateResult.Fail("Unknown or expired access token.");
        }

        var identity = new ClaimsIdentity(
            [
                new Claim("oid", grant.EntraOid),
                new Claim(AccessTokenPrincipal.TokenIdClaim, grant.TokenId.ToString()),
                new Claim(AccessTokenPrincipal.TeamIdClaim, grant.TeamId.ToString()),
                new Claim(AccessTokenPrincipal.ScopeClaim, MonitorEnums.ToApi(grant.Scope))
            ],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (_tooManyRequests)
        {
            return RequestLimits.WriteTooManyRequestsAsync(Context, AccessTokenLookupLimiter.RetryAfterSeconds);
        }

        Response.Headers.WWWAuthenticate = "Bearer";
        return base.HandleChallengeAsync(properties);
    }
}

public static class AccessTokenPrincipal
{
    internal const string TokenIdClaim = "yuzuy_token_id";
    internal const string TeamIdClaim = "yuzuy_token_team";
    internal const string ScopeClaim = "yuzuy_token_scope";

    /// <summary>True when an access token made the request, false for a signed-in person.</summary>
    public static bool IsAccessToken(this ClaimsPrincipal user) =>
        user.Identity is { IsAuthenticated: true, AuthenticationType: AccessTokenAuthHandler.SchemeName };

    public static Guid GetAccessTokenId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(TokenIdClaim)!);

    public static Guid GetAccessTokenTeamId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(TeamIdClaim)!);

    public static bool CanWrite(this ClaimsPrincipal user) =>
        !user.IsAccessToken() || user.HasClaim(ScopeClaim, MonitorEnums.ToApi(AccessTokenScope.Write));
}

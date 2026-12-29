using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace Yuzuy.Api.Auth;

public static class AuthExtensions
{
    public const string DevScheme = "DevHeaders";
    private const string SelectorScheme = "SessionOrAccessToken";

    /// <summary>Signed-in people only. The default for new endpoints: access tokens are let in explicitly.</summary>
    public const string ApiScopePolicy = "AccessAsUser";

    /// <summary>
    /// Signed-in people and access tokens. Needs <see cref="Endpoints.TeamMembershipFilter"/>, which keeps a token to its
    /// team and scope.
    /// </summary>
    public const string TeamResourcePolicy = "TeamResource";

    /// <summary>Access tokens only.</summary>
    public const string AccessTokenPolicy = "AccessToken";

    public static IServiceCollection AddYuzuyAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var tenantId = configuration["Entra:TenantId"];
        var clientId = configuration["Entra:ClientId"];
        var hasEntra = !string.IsNullOrWhiteSpace(tenantId) && !string.IsNullOrWhiteSpace(clientId);

        if (!hasEntra && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Entra:TenantId and Entra:ClientId must be configured outside Development.");
        }

        var primaryScheme = hasEntra ? JwtBearerDefaults.AuthenticationScheme : DevScheme;
        services.AddSingleton<AccessTokenLookupLimiter>();
        var authentication = services.AddAuthentication(SelectorScheme)
            .AddPolicyScheme(SelectorScheme, null, options => options.ForwardDefaultSelector = http =>
                AccessTokenAuthHandler.Handles(http.Request) ? AccessTokenAuthHandler.SchemeName : primaryScheme)
            .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthHandler>(AccessTokenAuthHandler.SchemeName, _ => { });

        if (hasEntra)
        {
            authentication.AddJwtBearer(options =>
            {
                options.Authority = $"https://{tenantId}.ciamlogin.com/{tenantId}/v2.0";
                options.Audience = clientId;
                options.MapInboundClaims = false;
            });
        }
        else
        {
            authentication.AddScheme<AuthenticationSchemeOptions, DevHeaderAuthHandler>(DevScheme, _ => { });
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(ApiScopePolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => IsSession(ctx.User)))
            .AddPolicy(TeamResourcePolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => ctx.User.IsAccessToken() || IsSession(ctx.User)))
            .AddPolicy(AccessTokenPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => ctx.User.IsAccessToken()));

        return services;

        // The development headers carry no scopes.
        bool IsSession(ClaimsPrincipal user) => !user.IsAccessToken() && (!hasEntra || HasApiScope(user));
    }

    private static bool HasApiScope(ClaimsPrincipal user) =>
        user.FindAll("scp")
            .Concat(user.FindAll("http://schemas.microsoft.com/identity/claims/scope"))
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains("access_as_user", StringComparer.Ordinal);
}

public sealed class DevHeaderAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string UserIdHeader = "X-Dev-User-Id";
    public const string UserEmailHeader = "X-Dev-User-Email";
    public const string UserNameHeader = "X-Dev-User-Name";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserIdHeader, out var oidValues) ||
            string.IsNullOrWhiteSpace(oidValues.ToString()))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim>
        {
            new("oid", oidValues.ToString().Trim())
        };

        if (Request.Headers.TryGetValue(UserEmailHeader, out var emailValues) &&
            !string.IsNullOrWhiteSpace(emailValues.ToString()))
        {
            claims.Add(new Claim("email", emailValues.ToString().Trim()));
        }

        if (Request.Headers.TryGetValue(UserNameHeader, out var nameValues) &&
            !string.IsNullOrWhiteSpace(nameValues.ToString()))
        {
            claims.Add(new Claim("name", nameValues.ToString().Trim()));
        }

        var identity = new ClaimsIdentity(claims, AuthExtensions.DevScheme);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, AuthExtensions.DevScheme);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

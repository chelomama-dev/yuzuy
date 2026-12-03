using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Yuzuy.Api.Auth;

public static class AuthExtensions
{
    public const string DevScheme = "DevHeaders";
    public const string ApiScopePolicy = "AccessAsUser";
    private const string SelectorScheme = "BearerSelector";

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

        var reviewer = ReviewerAccessOptions.Load(configuration);
        services.AddSingleton(reviewer);
        services.AddSingleton<ReviewerTokenService>();

        var primaryScheme = hasEntra ? JwtBearerDefaults.AuthenticationScheme : DevScheme;
        var authentication = services.AddAuthentication(reviewer.Enabled ? SelectorScheme : primaryScheme);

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

        if (reviewer.Enabled)
        {
            // Tokens issued by POST /api/auth/reviewer (ADR 0005); everything else keeps its usual scheme.
            authentication
                .AddJwtBearer(ReviewerTokenService.Scheme, options =>
                {
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = ReviewerTokenService.Issuer,
                        ValidAudience = ReviewerTokenService.Audience,
                        IssuerSigningKey = reviewer.GetSigningKey(),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        ClockSkew = TimeSpan.FromMinutes(1)
                    };
                })
                .AddPolicyScheme(SelectorScheme, SelectorScheme, options =>
                {
                    options.ForwardDefaultSelector = context =>
                        ReviewerTokenService.IsReviewerToken(context) ? ReviewerTokenService.Scheme : primaryScheme;
                });
        }

        if (!hasEntra)
        {
            services.AddAuthorizationBuilder()
                .AddPolicy(ApiScopePolicy, policy => policy.RequireAuthenticatedUser());

            return services;
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(ApiScopePolicy, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(ctx =>
                {
                    var scopes = ctx.User.FindAll("scp")
                        .Concat(ctx.User.FindAll("http://schemas.microsoft.com/identity/claims/scope"))
                        .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                    return scopes.Contains("access_as_user", StringComparer.Ordinal);
                });
            });

        return services;
    }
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

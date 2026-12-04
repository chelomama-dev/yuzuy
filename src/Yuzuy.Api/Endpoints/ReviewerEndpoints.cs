using System.Threading.RateLimiting;
using Yuzuy.Api.Auth;
using Yuzuy.Application.Reviewer;

namespace Yuzuy.Api.Endpoints;

/// <summary>Store-review sign-in (ADR 0005). Not mapped at all while reviewer access is disabled.</summary>
public static class ReviewerEndpoints
{
    public const string RateLimitPolicy = "reviewer-sign-in";

    public static IServiceCollection AddReviewerSignInRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // One global window: there is a single reviewer account, and behind the Container Apps
            // ingress the client IP is not trustworthy without forwarded-headers configuration.
            options.AddPolicy(RateLimitPolicy, _ => RateLimitPartition.GetFixedWindowLimiter(
                RateLimitPolicy,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });

    public static IEndpointRouteBuilder MapReviewerEndpoints(this IEndpointRouteBuilder app)
    {
        if (!app.ServiceProvider.GetRequiredService<ReviewerAccessOptions>().Enabled)
        {
            return app;
        }

        app.MapPost("/api/auth/reviewer", async (
            ReviewerSignInRequest? request,
            ReviewerTokenService tokens,
            ReviewerDemoSeeder seeder,
            CancellationToken ct) =>
        {
            if (!tokens.EmailMatches(request?.Email))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    detail: "Ese correo no tiene acceso de revisor.");
            }

            await seeder.EnsureDemoDataAsync(tokens.Identity, ct);
            return Results.Ok(tokens.IssueToken());
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicy);

        return app;
    }
}

using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Yuzuy.Application.Common;

namespace Yuzuy.Api;

/// <summary>
/// Request rate per user and body size (ADR 0012). In memory, so each replica counts on its own: it protects the
/// database, while exact allowances such as on-demand checks are counted in SQL.
/// </summary>
public static class RequestLimits
{
    public const int Burst = 60;
    public const int RequestsPerSecond = 2;
    public const int MaxInProgress = 10;
    public const long MaxBodyBytes = 1024 * 1024;

    public static WebApplicationBuilder AddRequestLimits(this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = MaxBodyBytes);

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(http => UserKey(http) is { } user
                    ? RateLimitPartition.GetConcurrencyLimiter(user, _ => new ConcurrencyLimiterOptions
                    {
                        PermitLimit = MaxInProgress,
                        QueueLimit = 0
                    })
                    : Unlimited),
                PartitionedRateLimiter.Create<HttpContext, string>(http => UserKey(http) is { } user
                    ? RateLimitPartition.GetTokenBucketLimiter(user, _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = Burst,
                        TokensPerPeriod = RequestsPerSecond,
                        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                        QueueLimit = 0
                    })
                    : Unlimited));
            options.OnRejected = async (context, _) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
                    ? Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds))
                    : 1;
                context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
                await Results.Problem(
                        statusCode: StatusCodes.Status429TooManyRequests,
                        title: "Too Many Requests",
                        detail: UserMessages.TooManyRequests)
                    .ExecuteAsync(context.HttpContext);
            };
        });

        return builder;
    }

    /// <summary>Health probes, and requests without a valid token, which get a 401 without reaching the database.</summary>
    private static RateLimitPartition<string> Unlimited => RateLimitPartition.GetNoLimiter(string.Empty);

    private static string? UserKey(HttpContext http) =>
        http.User.Identity?.IsAuthenticated == true
            ? http.User.FindFirstValue("oid") ?? http.User.FindFirstValue("sub")
            : null;
}

using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Yuzuy.Application.Common;
using Yuzuy.ServiceDefaults;

namespace Yuzuy.Api;

/// <summary>
/// Request rate per user (per token and address for pings) and body size. In memory, so each replica counts on its
/// own: it protects the database, while exact allowances such as on-demand checks are counted in SQL.
/// </summary>
public static class RequestLimits
{
    public const int Burst = 60;
    public const int RequestsPerSecond = 2;
    public const int MaxInProgress = 10;

    /// <summary>Per ping token. Enough for a job that retries, far less than a loop would send.</summary>
    public const int PingBurst = 10;
    public static readonly TimeSpan PingReplenishment = TimeSpan.FromSeconds(6);

    /// <summary>Per address, known tokens or not: bounds guessing. Many jobs can share one address.</summary>
    public const int PingAddressBurst = 100;
    public const int PingAddressPerSecond = 5;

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
                    : Unlimited),
                // Before the address: what a looping job loses here must not use up the allowance of its neighbours.
                PartitionedRateLimiter.Create<HttpContext, string>(http => PingTokenKey(http) is { } token
                    ? RateLimitPartition.GetTokenBucketLimiter(token, _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = PingBurst,
                        TokensPerPeriod = 1,
                        ReplenishmentPeriod = PingReplenishment,
                        QueueLimit = 0
                    })
                    : Unlimited),
                PartitionedRateLimiter.Create<HttpContext, string>(http => http.Request.Path.StartsWithSegments(Extensions.PingPath)
                    ? RateLimitPartition.GetTokenBucketLimiter(ClientAddress(http), _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = PingAddressBurst,
                        TokensPerPeriod = PingAddressPerSecond,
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

    private static string? PingTokenKey(HttpContext http) =>
        http.Request.Path.StartsWithSegments(Extensions.PingPath) ? http.Request.RouteValues["token"] as string : null;

    /// <summary>In production every request comes through Cloudflare, which sets this header itself.</summary>
    private static string ClientAddress(HttpContext http) =>
        http.Request.Headers["CF-Connecting-IP"].FirstOrDefault()
        ?? http.Connection.RemoteIpAddress?.ToString()
        ?? string.Empty;

    private static string? UserKey(HttpContext http) =>
        http.User.Identity?.IsAuthenticated == true
            ? http.User.FindFirstValue("oid") ?? http.User.FindFirstValue("sub")
            : null;
}

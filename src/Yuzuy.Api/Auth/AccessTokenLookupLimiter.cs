using System.Threading.RateLimiting;
using Yuzuy.Application.AccessTokens;

namespace Yuzuy.Api.Auth;

/// <summary>
/// Unlike a session, an access token needs a database lookup before <see cref="RequestLimits"/> can tell whose request it
/// is. This bounds the lookups: per token, and per address for tokens that don't exist. Valid tokens don't use up the
/// allowance of their address, which many CI jobs can share.
/// </summary>
public sealed class AccessTokenLookupLimiter : IDisposable
{
    public const int UnknownBurst = 30;
    public const int RetryAfterSeconds = 2;

    /// <summary>Per address. Also how far parallel requests can go past <see cref="UnknownBurst"/>.</summary>
    public const int MaxInProgress = 10;
    private const int MaxWaiting = 100;

    // By hash, so tokens don't stay in memory.
    private readonly PartitionedRateLimiter<string> _perToken = PartitionedRateLimiter.Create<string, string>(token =>
        RateLimitPartition.GetTokenBucketLimiter(
            Convert.ToHexString(AccessTokenSecret.Hash(token)),
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = RequestLimits.Burst,
                TokensPerPeriod = RequestLimits.RequestsPerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = 0
            }));

    private readonly PartitionedRateLimiter<HttpContext> _inProgress = PartitionedRateLimiter.Create<HttpContext, string>(http =>
        RateLimitPartition.GetConcurrencyLimiter(RequestLimits.ClientAddress(http), _ => new ConcurrencyLimiterOptions
        {
            PermitLimit = MaxInProgress,
            QueueLimit = MaxWaiting
        }));

    private readonly PartitionedRateLimiter<HttpContext> _unknown = PartitionedRateLimiter.Create<HttpContext, string>(http =>
        RateLimitPartition.GetTokenBucketLimiter(RequestLimits.ClientAddress(http), _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = UnknownBurst,
            TokensPerPeriod = 1,
            ReplenishmentPeriod = TimeSpan.FromSeconds(RetryAfterSeconds),
            QueueLimit = 0
        }));

    /// <summary>Null when the lookup must not happen; otherwise dispose the result once it is done.</summary>
    public async Task<IDisposable?> TryStartAsync(HttpContext http, string token, CancellationToken ct)
    {
        if (HasNoUnknownLeft(http))
        {
            return null;
        }

        using (var perToken = _perToken.AttemptAcquire(token))
        {
            if (!perToken.IsAcquired)
            {
                return null;
            }
        }

        var slot = await _inProgress.AcquireAsync(http, 1, ct);
        // Again, because the requests that were ahead may have used up the allowance while this one waited.
        if (slot.IsAcquired && !HasNoUnknownLeft(http))
        {
            return slot;
        }

        slot.Dispose();
        return null;
    }

    public void CountUnknown(HttpContext http) => _unknown.AttemptAcquire(http).Dispose();

    // Not AttemptAcquire(0): the bucket refills in fractions, and any fraction would count as available.
    private bool HasNoUnknownLeft(HttpContext http) => _unknown.GetStatistics(http) is { CurrentAvailablePermits: < 1 };

    public void Dispose()
    {
        _perToken.Dispose();
        _inProgress.Dispose();
        _unknown.Dispose();
    }
}

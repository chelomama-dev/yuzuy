using Microsoft.Extensions.Logging;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Stats;

public sealed record RollupRunSummary(
    int BucketsUpserted,
    int ChecksPruned,
    int BucketsPruned,
    int SnapshotsCleared);

public sealed class MonitorStatsRollupService(
    IMonitorStatsRepository stats,
    TimeProvider clock,
    ILogger<MonitorStatsRollupService> logger)
{
    /// <summary>Raw check results older than this are pruned after rollup.</summary>
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(30);

    /// <summary>Hourly buckets older than this are pruned. The API serves at most 720 hours.</summary>
    public static readonly TimeSpan BucketRetentionPeriod = TimeSpan.FromDays(31);

    /// <summary>Default lookback window for rolling up recent check results into hourly buckets.</summary>
    public static readonly TimeSpan DefaultLookback = TimeSpan.FromHours(48);

    public async Task<RollupRunSummary> RollupAndPruneAsync(
        TimeSpan? lookback = null,
        CancellationToken ct = default)
    {
        var nowUtc = clock.GetUtcNow();

        // First, so a rollup that fails (a full database, for one) cannot stop the space from being freed.
        var pruned = await stats.DeleteChecksOlderThanAsync(nowUtc - RetentionPeriod, ct);
        var bucketsPruned = await stats.DeleteBucketsOlderThanAsync(nowUtc - BucketRetentionPeriod, ct);
        var snapshotsCleared = await stats.ClearSnapshotsResolvedBeforeAsync(nowUtc - IncidentRetention.SnapshotPeriod, ct);

        var sinceUtc = MonitorHourlyStat.TruncateToHour(nowUtc - (lookback ?? DefaultLookback));

        var checks = await stats.ListChecksForRollupAsync(sinceUtc, ct);
        var buckets = ComputeBuckets(checks);

        if (buckets.Count > 0)
        {
            await stats.UpsertBucketsAsync(buckets, ct);
        }

        logger.LogDebug(
            "Hourly stats rollup finished: {Buckets} bucket(s) upserted, {Pruned} old check(s) and {BucketsPruned} old "
            + "bucket(s) pruned, {SnapshotsCleared} incident snapshot(s) cleared.",
            buckets.Count,
            pruned,
            bucketsPruned,
            snapshotsCleared);

        return new RollupRunSummary(buckets.Count, pruned, bucketsPruned, snapshotsCleared);
    }

    public static IReadOnlyList<MonitorHourlyStat> ComputeBuckets(IEnumerable<CheckResult> checks) =>
        checks
            .GroupBy(c => (c.MonitorId, c.TeamId, BucketStart: MonitorHourlyStat.TruncateToHour(c.ExecutedAtUtc)))
            .Select(g => ComputeBucket(g.Key.MonitorId, g.Key.TeamId, g.Key.BucketStart, g.ToList()))
            .OrderBy(b => b.MonitorId)
            .ThenBy(b => b.BucketStartUtc)
            .ToList();

    public static MonitorHourlyStat ComputeBucket(
        Guid monitorId,
        Guid teamId,
        DateTimeOffset bucketStartUtc,
        IReadOnlyList<CheckResult> checks)
    {
        if (checks.Count == 0)
        {
            throw new ArgumentException("At least one check is required to compute an hourly bucket.", nameof(checks));
        }

        var up = 0;
        var degraded = 0;
        var down = 0;
        long totalSum = 0;
        var latencies = new int[checks.Count];

        for (var i = 0; i < checks.Count; i++)
        {
            var check = checks[i];
            switch (check.Status)
            {
                case MonitorStatus.Up:
                    up++;
                    break;
                case MonitorStatus.Degraded:
                    degraded++;
                    break;
                case MonitorStatus.Down:
                    down++;
                    break;
            }

            latencies[i] = check.TotalMs;
            totalSum += check.TotalMs;
        }

        Array.Sort(latencies);
        var p95Index = Math.Clamp((int)Math.Ceiling(0.95 * latencies.Length) - 1, 0, latencies.Length - 1);

        return new MonitorHourlyStat
        {
            MonitorId = monitorId,
            TeamId = teamId,
            BucketStartUtc = MonitorHourlyStat.TruncateToHour(bucketStartUtc),
            TotalChecks = checks.Count,
            UpChecks = up,
            DegradedChecks = degraded,
            DownChecks = down,
            AvgTotalMs = (int)Math.Round((double)totalSum / checks.Count),
            P95TotalMs = latencies[p95Index],
            MaxTotalMs = latencies[^1]
        };
    }
}

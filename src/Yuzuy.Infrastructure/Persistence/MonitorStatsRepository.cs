using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class MonitorStatsRepository(YuzuyDbContext db) : IMonitorStatsRepository
{
    public async Task<IReadOnlyList<MonitorHourlyStat>> ListAsync(
        Guid teamId,
        Guid monitorId,
        DateTimeOffset sinceBucketStartUtc,
        CancellationToken ct) =>
        await db.MonitorHourlyStats
            .AsNoTracking()
            .Where(s => s.TeamId == teamId && s.MonitorId == monitorId && s.BucketStartUtc >= sinceBucketStartUtc)
            .OrderBy(s => s.BucketStartUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CheckResult>> ListChecksForRollupAsync(
        DateTimeOffset sinceUtc,
        CancellationToken ct) =>
        await db.CheckResults
            .AsNoTracking()
            .Where(c => c.ExecutedAtUtc >= sinceUtc)
            .ToListAsync(ct);

    public async Task UpsertBucketsAsync(IReadOnlyList<MonitorHourlyStat> buckets, CancellationToken ct)
    {
        if (buckets.Count == 0)
        {
            return;
        }

        var minBucket = buckets.Min(b => b.BucketStartUtc);
        var maxBucket = buckets.Max(b => b.BucketStartUtc);
        var monitorIds = buckets.Select(b => b.MonitorId).Distinct().ToList();

        var existing = await db.MonitorHourlyStats
            .Where(s => monitorIds.Contains(s.MonitorId)
                        && s.BucketStartUtc >= minBucket
                        && s.BucketStartUtc <= maxBucket)
            .ToDictionaryAsync(s => (s.MonitorId, s.BucketStartUtc), ct);

        foreach (var bucket in buckets)
        {
            if (existing.TryGetValue((bucket.MonitorId, bucket.BucketStartUtc), out var row))
            {
                row.TotalChecks = bucket.TotalChecks;
                row.UpChecks = bucket.UpChecks;
                row.DegradedChecks = bucket.DegradedChecks;
                row.DownChecks = bucket.DownChecks;
                row.AvgTotalMs = bucket.AvgTotalMs;
                row.P95TotalMs = bucket.P95TotalMs;
                row.MaxTotalMs = bucket.MaxTotalMs;
            }
            else
            {
                db.MonitorHourlyStats.Add(bucket);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public Task<int> DeleteChecksOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken ct) =>
        db.CheckResults
            .Where(c => c.ExecutedAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(ct);
}

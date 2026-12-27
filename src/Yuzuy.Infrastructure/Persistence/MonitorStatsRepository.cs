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

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        foreach (var bucket in buckets)
        {
            // Guard against concurrent monitor deletion (FK) and multi-replica races (PK) via HOLDLOCK MERGE.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                MERGE MonitorHourlyStats WITH (HOLDLOCK) AS target
                USING (
                    SELECT
                        {bucket.MonitorId} AS MonitorId,
                        {bucket.BucketStartUtc} AS BucketStartUtc,
                        {bucket.TeamId} AS TeamId,
                        {bucket.TotalChecks} AS TotalChecks,
                        {bucket.UpChecks} AS UpChecks,
                        {bucket.DegradedChecks} AS DegradedChecks,
                        {bucket.DownChecks} AS DownChecks,
                        {bucket.AvgTotalMs} AS AvgTotalMs,
                        {bucket.P95TotalMs} AS P95TotalMs,
                        {bucket.MaxTotalMs} AS MaxTotalMs
                    WHERE EXISTS (
                        SELECT 1 FROM Monitors
                        WHERE Id = {bucket.MonitorId} AND TeamId = {bucket.TeamId}
                    )
                ) AS src
                ON target.MonitorId = src.MonitorId AND target.BucketStartUtc = src.BucketStartUtc
                WHEN MATCHED THEN
                    UPDATE SET
                        TotalChecks = src.TotalChecks,
                        UpChecks = src.UpChecks,
                        DegradedChecks = src.DegradedChecks,
                        DownChecks = src.DownChecks,
                        AvgTotalMs = src.AvgTotalMs,
                        P95TotalMs = src.P95TotalMs,
                        MaxTotalMs = src.MaxTotalMs
                WHEN NOT MATCHED THEN
                    INSERT (MonitorId, BucketStartUtc, TeamId, TotalChecks, UpChecks, DegradedChecks, DownChecks, AvgTotalMs, P95TotalMs, MaxTotalMs)
                    VALUES (src.MonitorId, src.BucketStartUtc, src.TeamId, src.TotalChecks, src.UpChecks, src.DegradedChecks, src.DownChecks, src.AvgTotalMs, src.P95TotalMs, src.MaxTotalMs);
                """, ct);
        }

        await transaction.CommitAsync(ct);
    }

    public Task<int> DeleteBucketsOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken ct) =>
        db.MonitorHourlyStats
            .Where(s => s.BucketStartUtc < cutoffUtc)
            .ExecuteDeleteAsync(ct);

    public async Task<int> ClearSnapshotsResolvedBeforeAsync(DateTimeOffset cutoffUtc, CancellationToken ct)
    {
        // Two statements, so each one can use its own filtered index instead of scanning every incident.
        var lastOk = await db.Database.ExecuteSqlAsync($"""
            UPDATE Incidents
            SET LastOkCapturedAtUtc = NULL, LastOkHttpStatusCode = NULL, LastOkHeadersJson = NULL,
                LastOkBody = NULL, LastOkBodyTruncated = NULL
            WHERE ResolvedAtUtc < {cutoffUtc} AND LastOkCapturedAtUtc IS NOT NULL
            """, ct);

        var failure = await db.Database.ExecuteSqlAsync($"""
            UPDATE Incidents
            SET FailureCapturedAtUtc = NULL, FailureHttpStatusCode = NULL, FailureHeadersJson = NULL,
                FailureBody = NULL, FailureBodyTruncated = NULL
            WHERE ResolvedAtUtc < {cutoffUtc} AND FailureCapturedAtUtc IS NOT NULL
            """, ct);

        return lastOk + failure;
    }

    public Task<int> DeleteChecksOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken ct) =>
        db.CheckResults
            .Where(c => c.ExecutedAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(ct);
}

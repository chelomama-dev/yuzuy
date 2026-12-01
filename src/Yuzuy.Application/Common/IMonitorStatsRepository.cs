using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Common;

public interface IMonitorStatsRepository
{
    Task<IReadOnlyList<MonitorHourlyStat>> ListAsync(
        Guid teamId,
        Guid monitorId,
        DateTimeOffset sinceBucketStartUtc,
        CancellationToken ct);

    Task<IReadOnlyList<CheckResult>> ListChecksForRollupAsync(
        DateTimeOffset sinceUtc,
        CancellationToken ct);

    Task UpsertBucketsAsync(IReadOnlyList<MonitorHourlyStat> buckets, CancellationToken ct);

    Task<int> DeleteChecksOlderThanAsync(DateTimeOffset cutoffUtc, CancellationToken ct);
}

namespace Yuzuy.Application.Checks;

/// <summary>
/// How long the check scheduler sleeps between looks at the database. Azure SQL serverless only auto-pauses after
/// 15 minutes without any query, so the scheduler sleeps until the next check is due instead of polling on a short
/// fixed interval, and backs off to <see cref="IdlePollInterval"/> when no monitor is active.
/// </summary>
public sealed record CheckSchedulePolicy
{
    public const string SectionName = "Scheduler";

    /// <summary>Floor, so a due-but-leased monitor doesn't make the scheduler spin.</summary>
    public TimeSpan MinPollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Ceiling while monitors are active, so new or edited monitors are picked up within it.</summary>
    public TimeSpan MaxPollInterval { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Sleep when no monitor is active. Longer than the database auto-pause delay lets it pause, at the price of a new
    /// monitor waiting up to this long for its first scheduled check.
    /// </summary>
    public TimeSpan IdlePollInterval { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan NextDelay(DateTimeOffset nowUtc, DateTimeOffset? nextDueAtUtc)
    {
        if (nextDueAtUtc is null)
        {
            return IdlePollInterval;
        }

        var untilDue = nextDueAtUtc.Value - nowUtc;
        return untilDue < MinPollInterval ? MinPollInterval
            : untilDue > MaxPollInterval ? MaxPollInterval
            : untilDue;
    }
}

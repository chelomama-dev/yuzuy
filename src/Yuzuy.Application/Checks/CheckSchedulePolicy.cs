namespace Yuzuy.Application.Checks;

/// <summary>
/// How long the check scheduler sleeps between looks at the database: until the next check is due, but never longer
/// than <see cref="MaxPollInterval"/>, so a monitor created or resumed meanwhile (due immediately) gets its first
/// check within seconds. The database is a fixed-price DTU tier (ADR 0006), so a short poll costs nothing extra.
/// </summary>
public sealed record CheckSchedulePolicy
{
    public const string SectionName = "Scheduler";

    /// <summary>Floor, so a due-but-leased monitor doesn't make the scheduler spin.</summary>
    public TimeSpan MinPollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Ceiling while monitors are active, so new or edited monitors are picked up within it.</summary>
    public TimeSpan MaxPollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Sleep when no monitor is active: a new first monitor waits at most this long for its first check.</summary>
    public TimeSpan IdlePollInterval { get; init; } = TimeSpan.FromSeconds(5);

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

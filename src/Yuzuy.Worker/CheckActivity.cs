namespace Yuzuy.Worker;

/// <summary>
/// When this worker last claimed monitors to check, so housekeeping can skip runs (and leave the database asleep)
/// while nothing is being checked.
/// </summary>
public sealed class CheckActivity
{
    private long _lastClaimTicks;

    public DateTimeOffset? LastClaimAtUtc
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastClaimTicks);
            return ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }

    public void MarkClaimed(DateTimeOffset nowUtc) => Interlocked.Exchange(ref _lastClaimTicks, nowUtc.UtcTicks);
}

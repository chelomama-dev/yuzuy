using Yuzuy.Application.Checks;

namespace Yuzuy.UnitTests;

public sealed class CheckSchedulePolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static readonly CheckSchedulePolicy Policy = new()
    {
        MinPollInterval = TimeSpan.FromSeconds(5),
        MaxPollInterval = TimeSpan.FromMinutes(1),
        IdlePollInterval = TimeSpan.FromHours(6),
    };

    [Fact]
    public void NoActiveMonitors_SleepsForTheIdleInterval()
    {
        Assert.Equal(TimeSpan.FromHours(6), Policy.NextDelay(Now, nextDueAtUtc: null));
    }

    [Fact]
    public void NextCheckSoon_SleepsUntilItIsDue()
    {
        Assert.Equal(TimeSpan.FromSeconds(20), Policy.NextDelay(Now, Now.AddSeconds(20)));
    }

    [Fact]
    public void NextCheckFarAway_StillLooksAgainWithinTheMaxInterval()
    {
        // A monitor created or edited meanwhile must not wait for the far one.
        Assert.Equal(TimeSpan.FromMinutes(1), Policy.NextDelay(Now, Now.AddMinutes(30)));
    }

    [Fact]
    public void CheckAlreadyDue_WaitsTheMinimumInsteadOfSpinning()
    {
        // Due but leased (in flight here or in another replica): its lease or result moves it soon.
        Assert.Equal(TimeSpan.FromSeconds(5), Policy.NextDelay(Now, Now.AddSeconds(-30)));
    }

    [Fact]
    public void Defaults_PickUpANewMonitorWithinSeconds()
    {
        // A monitor is due as soon as it's created, so its first check must not wait for a long sleep.
        var defaults = new CheckSchedulePolicy();

        Assert.Equal(TimeSpan.FromSeconds(5), defaults.NextDelay(Now, Now.AddHours(1)));
        Assert.Equal(TimeSpan.FromSeconds(5), defaults.NextDelay(Now, nextDueAtUtc: null));
    }
}

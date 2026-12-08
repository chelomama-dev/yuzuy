using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Teams;

namespace Yuzuy.UnitTests;

public sealed class DomainEnumTests
{
    [Fact]
    public void TeamRole_DefinesMemberAndAdmin()
    {
        Assert.Equal([TeamRole.Member, TeamRole.Admin], Enum.GetValues<TeamRole>());
    }

    [Fact]
    public void MonitorStatus_DefinesExpectedStates()
    {
        Assert.Equal(
            [MonitorStatus.Up, MonitorStatus.Degraded, MonitorStatus.Down, MonitorStatus.Paused, MonitorStatus.Pending],
            Enum.GetValues<MonitorStatus>());
    }
}

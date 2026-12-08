namespace Yuzuy.Domain.Monitors;

public enum MonitorStatus
{
    Up = 0,
    Degraded = 1,
    Down = 2,
    Paused = 3,

    /// <summary>Not paused and never checked yet: neither up nor down until the first result lands.</summary>
    Pending = 4
}

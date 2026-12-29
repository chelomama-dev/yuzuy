namespace Yuzuy.Domain.Monitors;

public enum MonitorKind
{
    /// <summary>Yuzuy calls a URL.</summary>
    Http = 0,

    /// <summary>A job calls Yuzuy, which reports it down when no ping arrives in time.</summary>
    Heartbeat = 1
}

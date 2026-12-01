using Yuzuy.Domain.Incidents;

namespace Yuzuy.Domain.Monitors;

/// <summary>
/// Stores a monitor's most recent <see cref="MonitorStatus.Up"/> response snapshot in a separate table so the hot
/// <see cref="Monitor"/> table stays compact for scheduling queries.
/// </summary>
public sealed class MonitorSnapshot
{
    public Guid MonitorId { get; init; }

    public Guid TeamId { get; init; }

    public required ResponseSnapshot Snapshot { get; set; }
}

namespace Yuzuy.Domain.Incidents;

/// <summary>How much incident history is kept (ADR 0015). Open incidents are never trimmed.</summary>
public static class IncidentRetention
{
    /// <summary>The most the API can list for one monitor.</summary>
    public const int MaxPerMonitor = 100;

    /// <summary>Newest incidents of a monitor that keep their response snapshots.</summary>
    public const int MaxWithSnapshotsPerMonitor = 10;

    /// <summary>How long snapshots are kept after the incident is resolved.</summary>
    public static readonly TimeSpan SnapshotPeriod = TimeSpan.FromDays(30);
}

namespace Yuzuy.Application.Monitors;

/// <summary>
/// Limits every team has until paid plans exist (ADR 0006). They keep the Azure SQL Basic database (5 DTU, 2 GB)
/// comfortable; shorter intervals and more monitors are the levers for future paid plans.
/// </summary>
public static class FreePlanLimits
{
    public const int MinIntervalSeconds = 300;

    public const int MaxIntervalSeconds = 86400;

    public const int DefaultIntervalSeconds = MinIntervalSeconds;

    /// <summary>Monitors per team, paused ones included.</summary>
    public const int MaxMonitorsPerTeam = 20;

    /// <summary>On-demand checks (<c>check-now</c>) per user per UTC day, across all their teams.</summary>
    public const int MaxManualChecksPerUserPerDay = 10;
}

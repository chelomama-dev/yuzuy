namespace Yuzuy.Application.Monitors;

/// <summary>
/// Limits every user and team has until paid plans exist. They keep the Azure SQL Basic database (5 DTU, 2 GB)
/// comfortable; shorter intervals and more monitors are the levers for future paid plans.
/// </summary>
public static class FreePlanLimits
{
    public const int MinIntervalSeconds = 300;

    public const int MaxIntervalSeconds = 86400;

    public const int DefaultIntervalSeconds = MinIntervalSeconds;

    /// <summary>Monitors per team, paused ones and heartbeats included.</summary>
    public const int MaxMonitorsPerTeam = 20;

    /// <summary>Longer than for checks: a job that runs once a month is worth watching and costs nothing.</summary>
    public const int MaxPingPeriodSeconds = 31 * 86400;

    public const int MinPingGraceSeconds = 60;

    public const int MaxPingGraceSeconds = 7 * 86400;

    /// <summary>Teams per user, whatever the role. Every team has a member, so this bounds teams per account.</summary>
    public const int MaxTeamsPerUser = 5;

    /// <summary>Members plus open invitations per team; also bounds the alerts one incident sends.</summary>
    public const int MaxMembersPerTeam = 20;

    public const int MaxProjectsPerTeam = 20;

    /// <summary>Push devices per user. Registering another one removes the one unused for longest.</summary>
    public const int MaxDevicesPerUser = 10;

    /// <summary>Access tokens per user in each team, expired ones included.</summary>
    public const int MaxAccessTokensPerMember = 10;

    /// <summary>On-demand checks (<c>check-now</c>) per user per UTC day, across all their teams.</summary>
    public const int MaxManualChecksPerUserPerDay = 10;

    public const int MaxAlertChannelsPerTeam = 5;

    /// <summary>Alerts waiting for one channel. A server that stops answering must not fill the table.</summary>
    public const int MaxPendingAlertsPerChannel = 100;

    /// <summary>Test messages per user per UTC day, across all their teams: they go to any server the user names.</summary>
    public const int MaxChannelTestsPerUserPerDay = 20;
}

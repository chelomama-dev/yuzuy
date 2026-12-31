using Microsoft.EntityFrameworkCore;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Notifications;

namespace Yuzuy.Infrastructure.Persistence;

public sealed class CheckStore(YuzuyDbContext db) : ICheckStore
{
    public static readonly TimeSpan SpainBlockAlertInterval = TimeSpan.FromHours(12);

    private async Task EnqueueAlertEmailsAsync(
        Guid teamId,
        DateTimeOffset occurredAtUtc,
        List<AlertEvent> alerts,
        CancellationToken ct)
    {
        if (alerts.Count == 0)
        {
            return;
        }

        var recipients = await (
                from m in db.TeamMembers.AsNoTracking()
                where m.TeamId == teamId
                join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                where u.EmailAlertsEnabled && u.Email != null
                select u.Id)
            .ToListAsync(ct);

        foreach (var alert in alerts)
        {
            foreach (var userId in recipients)
            {
                db.EmailOutbox.Add(new EmailOutboxMessage
                {
                    UserId = userId,
                    TeamId = alert.TeamId,
                    MonitorId = alert.MonitorId,
                    IncidentId = alert.IncidentId,
                    AlertType = alert.TypeKey,
                    MonitorName = alert.MonitorName,
                    Severity = alert.Severity?.ToString(),
                    ErrorSummary = Truncate(alert.ErrorSummary, 1024),
                    SslDaysRemaining = alert.SslDaysRemaining,
                    OccurredAtUtc = occurredAtUtc,
                    CreatedAtUtc = occurredAtUtc,
                    NextAttemptAtUtc = occurredAtUtc
                });
            }
        }
    }

    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];

    public async Task<IReadOnlyList<MonitorRef>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct) =>
        // UPDLOCK: no one else can take the rows we picked. READPAST: skip the rows other replicas are picking right
        // now instead of queueing behind them. ROWLOCK: don't let that skip whole pages.
        await db.Database
            .SqlQuery<MonitorRef>($"""
                WITH due AS (
                    SELECT TOP ({max}) Id, TeamId, LockedUntilUtc
                    FROM Monitors WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE IsPaused = 0
                        AND NextRunAtUtc <= {nowUtc}
                        AND (LockedUntilUtc IS NULL OR LockedUntilUtc <= {nowUtc})
                    ORDER BY NextRunAtUtc
                )
                UPDATE due
                SET LockedUntilUtc = {leaseUntilUtc}
                OUTPUT inserted.TeamId, inserted.Id AS MonitorId
                """)
            .ToListAsync(ct);

    public Task<DateTimeOffset?> GetNextDueAtAsync(CancellationToken ct) =>
        db.Monitors
            .Where(m => !m.IsPaused)
            .MinAsync(m => (DateTimeOffset?)m.NextRunAtUtc, ct);

    public Task<Monitor?> GetForCheckAsync(MonitorRef monitor, CancellationToken ct) =>
        db.Monitors
            .AsNoTracking()
            .Include(m => m.Assertions)
            .FirstOrDefaultAsync(m => m.TeamId == monitor.TeamId && m.Id == monitor.MonitorId, ct);

    public async Task<RecordCheckResult> TryRecordAsync(
        CheckResult result,
        CheckOutcome outcome,
        string? incidentErrorSummary,
        DateTimeOffset? nextRunAtUtc,
        HeartbeatSignal? heartbeat,
        SpainBlockUpdate? spainBlock,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var blockedInSpainBy = spainBlock?.Operators is { } operators ? string.Join(',', operators) : null;
        var target = db.Monitors.Where(m => m.TeamId == result.TeamId && m.Id == result.MonitorId);
        if (heartbeat == HeartbeatSignal.Missed)
        {
            target = target.Where(m => !m.IsPaused && m.NextRunAtUtc <= result.ExecutedAtUtc);
        }

        var updated = await target
            .ExecuteUpdateAsync(
                s =>
                {
                    s.SetProperty(m => m.Status, m => m.IsPaused ? MonitorStatus.Paused : result.Status);
                    s.SetProperty(m => m.LastCheckedAtUtc, result.ExecutedAtUtc);
                    s.SetProperty(m => m.LastTotalMs, result.TotalMs);

                    if (heartbeat is not null)
                    {
                        s.SetProperty(m => m.LastSignalStatus, result.Status);
                    }

                    if (heartbeat == HeartbeatSignal.Ping)
                    {
                        s.SetProperty(m => m.LastPingAtUtc, result.ExecutedAtUtc);
                    }

                    // Keep the last known certificate when this attempt never got to see one.
                    if (outcome.SslExpiresAtUtc is not null)
                    {
                        s.SetProperty(m => m.SslExpiresAtUtc, outcome.SslExpiresAtUtc);
                        s.SetProperty(m => m.SslIssuer, outcome.SslIssuer);
                    }

                    if (spainBlock is not null)
                    {
                        s.SetProperty(m => m.BlockedInSpainBy, blockedInSpainBy);
                        s.SetProperty(m => m.BlockedInSpainSeenAtUtc, result.ExecutedAtUtc);
                    }

                    if (nextRunAtUtc is not null)
                    {
                        s.SetProperty(m => m.NextRunAtUtc, nextRunAtUtc.Value);
                        s.SetProperty(m => m.LockedUntilUtc, (DateTimeOffset?)null);
                    }
                },
                ct);

        if (updated == 0)
        {
            return RecordCheckResult.NotRecorded;
        }

        // Now that the monitor row is exclusively locked in this transaction, read its committed metadata.
        var monitorState = await db.Monitors
            .AsNoTracking()
            .Where(m => m.TeamId == result.TeamId && m.Id == result.MonitorId)
            .Select(m => new
            {
                m.Name,
                m.IsPaused,
                m.LastSslAlertThresholdDays,
                m.LastSslAlertExpiresAtUtc
            })
            .FirstOrDefaultAsync(ct);

        if (monitorState is null)
        {
            return RecordCheckResult.NotRecorded;
        }

        db.CheckResults.Add(result);
        var alerts = new List<AlertEvent>();

        if (!monitorState.IsPaused)
        {
            await ApplyIncidentAndSnapshotTransitionsAsync(
                result, outcome, incidentErrorSummary, monitorState.Name, alerts, ct);
            await ApplySslExpiryTransitionAsync(
                result,
                outcome,
                monitorState.Name,
                monitorState.LastSslAlertExpiresAtUtc,
                monitorState.LastSslAlertThresholdDays,
                alerts,
                ct);
        }

        // Same transaction as the incident change: no incident without its emails, no email for a rolled-back one.
        await EnqueueAlertEmailsAsync(result.TeamId, result.ExecutedAtUtc, alerts, ct);

        // After the emails, on purpose: a match day hits most teams at once, and the 100 emails an hour ACS allows are
        // for incidents.
        if (!monitorState.IsPaused
            && result.Status != MonitorStatus.Down
            && spainBlock is { WasReachable: true, Operators.Count: > 0 }
            && await TryClaimSpainBlockAlertAsync(result.TeamId, result.ExecutedAtUtc, ct))
        {
            alerts.Add(new AlertEvent(
                AlertEventType.BlockedInSpain,
                result.TeamId,
                result.MonitorId,
                monitorState.Name,
                BlockedBy: spainBlock.Operators));
        }

        await db.SaveChangesAsync(ct);

        if (alerts.Any(a => a.Type == AlertEventType.IncidentOpened))
        {
            await TrimIncidentsAsync(result.TeamId, result.MonitorId, ct);
        }

        await transaction.CommitAsync(ct);
        return new RecordCheckResult(true, alerts);
    }

    public Task RescheduleAsync(MonitorRef monitor, DateTimeOffset nextRunAtUtc, CancellationToken ct) =>
        db.Monitors
            .Where(m => m.TeamId == monitor.TeamId && m.Id == monitor.MonitorId)
            .ExecuteUpdateAsync(
                s => s
                    // A ping may have moved the deadline since the claim; bringing it back would raise a false alert.
                    .SetProperty(m => m.NextRunAtUtc, m =>
                        m.Kind == MonitorKind.Heartbeat && m.NextRunAtUtc > nextRunAtUtc ? m.NextRunAtUtc : nextRunAtUtc)
                    .SetProperty(m => m.LockedUntilUtc, (DateTimeOffset?)null),
                ct);

    private async Task ApplyIncidentAndSnapshotTransitionsAsync(
        CheckResult result,
        CheckOutcome outcome,
        string? errorSummary,
        string monitorName,
        List<AlertEvent> alerts,
        CancellationToken ct)
    {
        var openIncident = await db.Incidents
            .FirstOrDefaultAsync(
                i => i.TeamId == result.TeamId
                     && i.MonitorId == result.MonitorId
                     && i.Status == IncidentStatus.Open,
                ct);

        if (result.Status == MonitorStatus.Up)
        {
            if (outcome.HttpStatusCode is not null)
            {
                var okSnapshot = BuildSnapshot(result.ExecutedAtUtc, outcome);
                var existing = await db.MonitorSnapshots
                    .FirstOrDefaultAsync(s => s.TeamId == result.TeamId && s.MonitorId == result.MonitorId, ct);

                if (existing is null)
                {
                    db.MonitorSnapshots.Add(new MonitorSnapshot
                    {
                        MonitorId = result.MonitorId,
                        TeamId = result.TeamId,
                        Snapshot = okSnapshot
                    });
                }
                else
                {
                    existing.Snapshot = okSnapshot;
                }
            }

            if (openIncident is not null && openIncident.Resolve(result.ExecutedAtUtc))
            {
                alerts.Add(new AlertEvent(
                    AlertEventType.IncidentResolved,
                    result.TeamId,
                    result.MonitorId,
                    monitorName,
                    openIncident.Id,
                    openIncident.Severity));
            }

            return;
        }

        if (result.Status is not (MonitorStatus.Degraded or MonitorStatus.Down))
        {
            return;
        }

        var failureSnapshot = outcome.HttpStatusCode is not null
            ? BuildSnapshot(result.ExecutedAtUtc, outcome)
            : null;

        if (openIncident is null)
        {
            var lastOk = await db.MonitorSnapshots
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.TeamId == result.TeamId && s.MonitorId == result.MonitorId, ct);

            var incident = Incident.Open(
                result.TeamId,
                result.MonitorId,
                result.Status,
                errorSummary,
                result.ExecutedAtUtc,
                lastOk?.Snapshot,
                failureSnapshot);

            db.Incidents.Add(incident);
            alerts.Add(new AlertEvent(
                AlertEventType.IncidentOpened,
                result.TeamId,
                result.MonitorId,
                monitorName,
                incident.Id,
                incident.Severity,
                incident.ErrorSummary));
        }
        else if (result.Status == MonitorStatus.Down
                 && openIncident.EscalateToDown(errorSummary, failureSnapshot))
        {
            alerts.Add(new AlertEvent(
                AlertEventType.IncidentEscalated,
                result.TeamId,
                result.MonitorId,
                monitorName,
                openIncident.Id,
                openIncident.Severity,
                openIncident.ErrorSummary));
        }
    }

    private async Task ApplySslExpiryTransitionAsync(
        CheckResult result,
        CheckOutcome outcome,
        string monitorName,
        DateTimeOffset? lastAlertExpiresAtUtc,
        int? lastAlertThresholdDays,
        List<AlertEvent> alerts,
        CancellationToken ct)
    {
        if (outcome.SslExpiresAtUtc is not { } expiresAtUtc)
        {
            return;
        }

        var crossedThreshold = SslExpiryPolicy.EvaluateAlertThreshold(
            expiresAtUtc,
            result.SslDaysRemaining,
            lastAlertExpiresAtUtc,
            lastAlertThresholdDays);

        if (crossedThreshold is { } threshold)
        {
            await db.Monitors
                .Where(m => m.TeamId == result.TeamId && m.Id == result.MonitorId)
                .ExecuteUpdateAsync(
                    s => s
                        .SetProperty(m => m.LastSslAlertThresholdDays, threshold)
                        .SetProperty(m => m.LastSslAlertExpiresAtUtc, expiresAtUtc),
                    ct);

            alerts.Add(new AlertEvent(
                AlertEventType.SslExpiring,
                result.TeamId,
                result.MonitorId,
                monitorName,
                SslDaysRemaining: result.SslDaysRemaining));
        }
        else if (lastAlertExpiresAtUtc is not null
                 && lastAlertExpiresAtUtc.Value != expiresAtUtc
                 && SslExpiryPolicy.GetThreshold(result.SslDaysRemaining) is null)
        {
            // Certificate was renewed beyond the alert window; clear stale alert state.
            await db.Monitors
                .Where(m => m.TeamId == result.TeamId && m.Id == result.MonitorId)
                .ExecuteUpdateAsync(
                    s => s
                        .SetProperty(m => m.LastSslAlertThresholdDays, (int?)null)
                        .SetProperty(m => m.LastSslAlertExpiresAtUtc, (DateTimeOffset?)null),
                    ct);
        }
    }

    /// <summary>One alert per team and match day, whatever the number of monitors and of times the block comes back.</summary>
    private async Task<bool> TryClaimSpainBlockAlertAsync(Guid teamId, DateTimeOffset nowUtc, CancellationToken ct)
    {
        var quietSince = nowUtc - SpainBlockAlertInterval;
        return await db.Teams
            .Where(t => t.Id == teamId && (t.LastSpainBlockAlertAtUtc == null || t.LastSpainBlockAlertAtUtc <= quietSince))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.LastSpainBlockAlertAtUtc, nowUtc), ct) > 0;
    }

    private static ResponseSnapshot BuildSnapshot(DateTimeOffset executedAtUtc, CheckOutcome outcome) =>
        ResponseSnapshot.Create(executedAtUtc, outcome.HttpStatusCode, outcome.ResponseHeaders, outcome.ResponseBody);

    /// <summary>
    /// Applies the per-monitor retention limits. Runs when an incident opens, while this transaction holds the
    /// monitor's row, so they hold at every moment without scanning other monitors.
    /// </summary>
    private async Task TrimIncidentsAsync(Guid teamId, Guid monitorId, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"""
            WITH ranked AS (
                SELECT Status, ROW_NUMBER() OVER (ORDER BY StartedAtUtc DESC, Id DESC) AS Position
                FROM Incidents
                WHERE TeamId = {teamId} AND MonitorId = {monitorId}
            )
            DELETE FROM ranked
            WHERE Position > {IncidentRetention.MaxPerMonitor} AND Status = 'Resolved'
            """, ct);

        await db.Database.ExecuteSqlAsync($"""
            WITH ranked AS (
                SELECT *, ROW_NUMBER() OVER (ORDER BY StartedAtUtc DESC, Id DESC) AS Position
                FROM Incidents
                WHERE TeamId = {teamId} AND MonitorId = {monitorId}
            )
            UPDATE ranked
            SET LastOkCapturedAtUtc = NULL, LastOkHttpStatusCode = NULL, LastOkHeadersJson = NULL,
                LastOkBody = NULL, LastOkBodyTruncated = NULL,
                FailureCapturedAtUtc = NULL, FailureHttpStatusCode = NULL, FailureHeadersJson = NULL,
                FailureBody = NULL, FailureBodyTruncated = NULL
            WHERE Position > {IncidentRetention.MaxWithSnapshotsPerMonitor}
                AND Status = 'Resolved'
                AND (LastOkCapturedAtUtc IS NOT NULL OR FailureCapturedAtUtc IS NOT NULL)
            """, ct);
    }
}

using System.Globalization;
using Microsoft.Extensions.Logging;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Common;
using Yuzuy.Application.Monitors;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Checks;

/// <summary>Runs one check end to end: decrypt, request, evaluate, persist, and dispatch alerts. Shared by the API and the worker.</summary>
public sealed class CheckExecutor(
    ICheckStore store,
    ICheckRunner runner,
    MonitorSecrets secrets,
    IAlertDispatcher alerts,
    SpainBlockList spainBlocks,
    TimeProvider clock,
    ILogger<CheckExecutor> logger)
{
    /// <summary>Wait before confirming that a monitor that looked fine is really down.</summary>
    public static readonly TimeSpan ConfirmationDelay = TimeSpan.FromSeconds(2);

    /// <summary>How late a block can reach us: the source measures every few minutes and we read it every five.</summary>
    private static readonly TimeSpan BlockListDelay = TimeSpan.FromMinutes(10);

    /// <summary>On demand: one attempt, schedule untouched. Null when the monitor doesn't exist.</summary>
    public async Task<CheckResult?> CheckNowAsync(MonitorRef monitorRef, CancellationToken ct)
    {
        var monitor = await store.GetForCheckAsync(monitorRef, ct);
        return monitor is null ? null : await RunAsync(monitor, isScheduled: false, ct);
    }

    /// <summary>
    /// Scheduled: confirms a failure with a second attempt before reporting a monitor down, then reschedules it.
    /// Null when the monitor was deleted or paused after it was claimed.
    /// </summary>
    public async Task<CheckResult?> RunScheduledAsync(MonitorRef monitorRef, CancellationToken ct)
    {
        var monitor = await store.GetForCheckAsync(monitorRef, ct);
        if (monitor is null)
        {
            return null;
        }

        if (monitor.IsPaused)
        {
            await store.RescheduleAsync(monitorRef, monitor.NextRunAtUtc, ct);
            return null;
        }

        return monitor.Kind == MonitorKind.Heartbeat
            ? await RecordMissedPingAsync(monitor, ct)
            : await RunAsync(monitor, isScheduled: true, ct);
    }

    /// <summary>
    /// The worker only claims a heartbeat once its deadline has passed. Later periods without a ping are recorded too,
    /// so the history shows every one. Null when a ping arrived meanwhile.
    /// </summary>
    private async Task<CheckResult?> RecordMissedPingAsync(Monitor monitor, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var summary = monitor.LastPingAtUtc is { } last
            ? string.Create(CultureInfo.InvariantCulture, $"No ping arrived in time. Last one: {last.UtcDateTime:yyyy-MM-dd HH:mm} UTC.")
            : "No ping arrived in time.";

        // Pings go through our API's addresses: a job in Spain can't deliver them while they are blocked.
        var expectedAt = monitor.NextRunAtUtc.AddSeconds(-monitor.GraceSeconds) - BlockListDelay;
        if (spainBlocks.OwnApiBlockedSince(expectedAt) is { Count: > 0 } operators)
        {
            summary += $" {string.Join(", ", operators)} blocked Yuzuy's address in Spain around that time, so a job there may have run without being able to report it.";
        }

        var result = new CheckResult
        {
            TeamId = monitor.TeamId,
            MonitorId = monitor.Id,
            ExecutedAtUtc = now,
            Status = MonitorStatus.Down,
            ErrorSummary = summary
        };

        var recorded = await store.TryRecordAsync(
            result, new CheckOutcome(), summary, now.AddSeconds(monitor.IntervalSeconds), HeartbeatSignal.Missed, spainBlock: null, ct);
        if (!recorded.Recorded)
        {
            return null;
        }

        await alerts.DispatchAllAsync(recorded.Alerts, logger, ct);
        return result;
    }

    private async Task<CheckResult?> RunAsync(Monitor monitor, bool isScheduled, CancellationToken ct)
    {
        var startedAt = clock.GetUtcNow();
        var (executedAt, outcome, evaluation) = await AttemptAsync(monitor, ct);

        var needsConfirmation = isScheduled
            && evaluation.Status == MonitorStatus.Down
            && monitor.Status != MonitorStatus.Down
            && !outcome.IsBlocked;
        if (needsConfirmation)
        {
            await Task.Delay(ConfirmationDelay, clock, ct);
            (executedAt, outcome, evaluation) = await AttemptAsync(monitor, ct);
        }

        var result = new CheckResult
        {
            TeamId = monitor.TeamId,
            MonitorId = monitor.Id,
            ExecutedAtUtc = executedAt,
            Status = evaluation.Status,
            HttpStatusCode = outcome.HttpStatusCode,
            DnsMs = outcome.DnsMs,
            TcpMs = outcome.TcpMs,
            TlsMs = outcome.TlsMs,
            TtfbMs = outcome.TtfbMs,
            TotalMs = outcome.TotalMs,
            SslDaysRemaining = Monitor.DaysUntil(outcome.SslExpiresAtUtc, executedAt),
            ErrorSummary = AssertionEvaluator.Truncate(evaluation.ErrorSummary, AssertionEvaluator.MaxCheckSummaryLength)
        };

        var spainBlock = spainBlocks.IsActive
            ? new SpainBlockUpdate(
                spainBlocks.OperatorsBlocking(outcome.Addresses),
                WasReachable: monitor.Status == MonitorStatus.Down || string.IsNullOrEmpty(monitor.BlockedInSpainBy))
            : null;
        DateTimeOffset? nextRunAt = isScheduled ? startedAt.AddSeconds(monitor.IntervalSeconds) : null;
        var recorded = await store.TryRecordAsync(result, outcome, evaluation.ErrorSummary, nextRunAt, heartbeat: null, spainBlock, ct);
        if (!recorded.Recorded)
        {
            return null;
        }

        await alerts.DispatchAllAsync(recorded.Alerts, logger, ct);
        return result;
    }

    private async Task<(DateTimeOffset ExecutedAt, CheckOutcome Outcome, CheckEvaluation Evaluation)> AttemptAsync(
        Monitor monitor,
        CancellationToken ct)
    {
        var executedAt = clock.GetUtcNow();
        var outcome = secrets.TryGet(monitor, out var headers, out var body)
            ? await runner.RunAsync(
                new CheckRequest(monitor.Url, monitor.HttpMethod, headers, body, monitor.TimeoutMs), ct)
            : new CheckOutcome { Error = "The stored headers or body could not be decrypted; set them again." };

        var assertions = monitor.Assertions.OrderBy(a => a.Position);
        return (executedAt, outcome, AssertionEvaluator.Evaluate(outcome, assertions, executedAt));
    }
}

using Microsoft.Extensions.Logging;

namespace Yuzuy.Application.Alerts;

internal static class AlertDispatcherExtensions
{
    /// <summary>Sends every alert; one that fails is logged, because the result behind it is already saved.</summary>
    public static async Task DispatchAllAsync(
        this IAlertDispatcher dispatcher,
        IReadOnlyList<AlertEvent> alerts,
        ILogger logger,
        CancellationToken ct)
    {
        foreach (var alert in alerts)
        {
            try
            {
                await dispatcher.DispatchAsync(alert, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(
                    ex,
                    "Alert dispatch failed for {AlertType} on monitor {MonitorId}.",
                    alert.TypeKey,
                    alert.MonitorId);
            }
        }
    }
}

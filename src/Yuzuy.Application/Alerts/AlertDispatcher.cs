using Microsoft.Extensions.Logging;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.Application.Alerts;

public sealed class AlertDispatcher(
    IAlertRecipientRepository recipients,
    IPushNotificationSender sender,
    TimeProvider clock,
    ILogger<AlertDispatcher> logger) : IAlertDispatcher
{
    public async Task DispatchAsync(AlertEvent alert, CancellationToken ct)
    {
        var teamRecipients = await recipients.GetTeamRecipientsAsync(alert.TeamId, ct);
        if (teamRecipients.Count == 0)
        {
            return;
        }

        var nowUtc = clock.GetUtcNow();
        var message = BuildMessage(alert);
        var invalidInstallations = new List<Guid>();

        foreach (var recipient in teamRecipients)
        {
            if (recipient.Devices.Count == 0)
            {
                continue;
            }

            if (QuietHoursEvaluator.IsInQuietHours(nowUtc, recipient.TimeZone, recipient.QuietHoursStart, recipient.QuietHoursEnd))
            {
                continue;
            }

            foreach (var device in recipient.Devices)
            {
                try
                {
                    var status = await sender.SendAsync(device.PushToken, device.Platform, message, ct);
                    if (status == PushSendStatus.InvalidToken)
                    {
                        invalidInstallations.Add(device.InstallationId);
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning(
                        ex,
                        "Failed to dispatch {AlertType} notification to installation {InstallationId}.",
                        alert.TypeKey,
                        device.InstallationId);
                }
            }
        }

        if (invalidInstallations.Count > 0)
        {
            await recipients.DeleteDevicesAsync(invalidInstallations, ct);
            logger.LogInformation(
                "Removed {Count} invalid push device registration(s) for team {TeamId}.",
                invalidInstallations.Count,
                alert.TeamId);
        }
    }

    public static PushNotificationMessage BuildMessage(AlertEvent alert)
    {
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["type"] = alert.TypeKey,
            ["teamId"] = alert.TeamId.ToString(),
            ["monitorId"] = alert.MonitorId.ToString()
        };

        if (alert.Type != AlertEventType.SslExpiring && alert.IncidentId is { } incidentId)
        {
            data["incidentId"] = incidentId.ToString();
        }

        var (title, body) = alert.Type switch
        {
            AlertEventType.IncidentOpened => (
                alert.Severity == MonitorStatus.Degraded
                    ? $"Monitor degradado: {alert.MonitorName}"
                    : $"Monitor caído: {alert.MonitorName}",
                alert.ErrorSummary ?? "Se detectó un fallo en el monitor."),
            AlertEventType.IncidentEscalated => (
                $"Incidente escalado a caído: {alert.MonitorName}",
                alert.ErrorSummary ?? "El monitor pasó de degradado a caído."),
            AlertEventType.IncidentResolved => (
                $"Incidente resuelto: {alert.MonitorName}",
                "El monitor vuelve a responder correctamente."),
            AlertEventType.SslExpiring => (
                $"Certificado SSL próximo a caducar: {alert.MonitorName}",
                alert.SslDaysRemaining is <= 0
                    ? "El certificado SSL ha caducado o caduca hoy."
                    : alert.SslDaysRemaining == 1
                        ? "El certificado SSL caduca en 1 día."
                        : $"El certificado SSL caduca en {alert.SslDaysRemaining} días."),
            _ => throw new ArgumentOutOfRangeException(nameof(alert), alert.Type, null)
        };

        return new PushNotificationMessage(title, body, data);
    }
}

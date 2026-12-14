using Microsoft.Extensions.Logging;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Users;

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
        // One message per language, built on first use.
        var messages = new Dictionary<string, PushNotificationMessage>(StringComparer.Ordinal);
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

            var language = UserLanguages.Resolve(recipient.Language);
            if (!messages.TryGetValue(language, out var message))
            {
                message = BuildMessage(alert, language);
                messages[language] = message;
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

    /// <summary>The push notification for <paramref name="alert"/> in <paramref name="language"/> (English when unknown).</summary>
    public static PushNotificationMessage BuildMessage(AlertEvent alert, string? language)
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

        var (title, body) = AlertTexts.For(language).Push(alert);

        return new PushNotificationMessage(title, body, data);
    }
}

using System.Collections.Concurrent;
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
    /// <summary>The check waits for its notifications, so they can't take longer than this in total.</summary>
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(15);

    private const int MaxConcurrentSends = 10;

    private static readonly string?[] SpanishTimeZones = ["Europe/Madrid", "Atlantic/Canary", "Africa/Ceuta"];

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
        var pending = new List<(RecipientDevice Device, PushNotificationMessage Message)>();

        foreach (var recipient in teamRecipients)
        {
            if (recipient.Devices.Count == 0)
            {
                continue;
            }

            // Elsewhere the site works, so the alert would only be noise.
            if (alert.Type == AlertEventType.BlockedInSpain && !SpanishTimeZones.Contains(recipient.TimeZone))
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

            pending.AddRange(recipient.Devices.Select(device => (device, message)));
        }

        var invalidInstallations = await SendAllAsync(alert, pending, ct);
        if (invalidInstallations.Count > 0)
        {
            await recipients.DeleteDevicesAsync(invalidInstallations, ct);
            logger.LogInformation(
                "Removed {Count} invalid push device registration(s) for team {TeamId}.",
                invalidInstallations.Count,
                alert.TeamId);
        }
    }

    /// <summary>Returns the installations whose token is no longer valid.</summary>
    private async Task<IReadOnlyCollection<Guid>> SendAllAsync(
        AlertEvent alert,
        List<(RecipientDevice Device, PushNotificationMessage Message)> pending,
        CancellationToken ct)
    {
        var invalidInstallations = new ConcurrentBag<Guid>();
        using var timeout = new CancellationTokenSource(SendTimeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentSends, CancellationToken = linked.Token };

        try
        {
            await Parallel.ForEachAsync(pending, options, async (item, sendCt) =>
            {
                try
                {
                    var status = await sender.SendAsync(item.Device.PushToken, item.Device.Platform, item.Message, sendCt);
                    if (status == PushSendStatus.InvalidToken)
                    {
                        invalidInstallations.Add(item.Device.InstallationId);
                    }
                }
                catch (Exception ex) when (!sendCt.IsCancellationRequested)
                {
                    logger.LogWarning(
                        ex,
                        "Failed to dispatch {AlertType} notification to installation {InstallationId}.",
                        alert.TypeKey,
                        item.Device.InstallationId);
                }
            });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(
                "Stopped sending {AlertType} notifications for team {TeamId} after {Seconds} s.",
                alert.TypeKey,
                alert.TeamId,
                SendTimeout.TotalSeconds);
        }

        return invalidInstallations;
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

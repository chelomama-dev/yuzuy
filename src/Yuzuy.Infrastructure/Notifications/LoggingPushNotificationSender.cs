using Microsoft.Extensions.Logging;
using Yuzuy.Application.Alerts;

namespace Yuzuy.Infrastructure.Notifications;

/// <summary>
/// Default no-op push notification sender used in Development or when FCM credentials are not configured.
/// Never logs push tokens.
/// </summary>
public sealed class LoggingPushNotificationSender(ILogger<LoggingPushNotificationSender> logger) : IPushNotificationSender
{
    public Task<PushSendStatus> SendAsync(
        string pushToken,
        string platform,
        PushNotificationMessage message,
        CancellationToken ct)
    {
        message.Data.TryGetValue("type", out var type);
        message.Data.TryGetValue("teamId", out var teamId);
        message.Data.TryGetValue("monitorId", out var monitorId);

        logger.LogInformation(
            "FCM unconfigured; skipping push delivery for {AlertType} (team={TeamId}, monitor={MonitorId}, platform={Platform}).",
            type,
            teamId,
            monitorId,
            platform);

        return Task.FromResult(PushSendStatus.Sent);
    }
}

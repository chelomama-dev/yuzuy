using Microsoft.Extensions.Logging;
using Yuzuy.Application.Alerts.Email;

namespace Yuzuy.Infrastructure.Notifications;

/// <summary>Used when no ACS endpoint is configured (local dev, tests): logs the subject, never the address.</summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct)
    {
        logger.LogInformation("Email sending is not configured; would have sent \"{Subject}\".", email.Subject);
        return Task.FromResult(EmailSendResult.Sent);
    }
}

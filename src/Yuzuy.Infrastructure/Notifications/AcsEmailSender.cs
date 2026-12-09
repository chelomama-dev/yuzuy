using Azure;
using Azure.Communication.Email;
using Microsoft.Extensions.Logging;
using Yuzuy.Application.Alerts.Email;
using EmailSendResult = Yuzuy.Application.Alerts.Email.EmailSendResult;

namespace Yuzuy.Infrastructure.Notifications;

/// <summary>Sends alert emails through Azure Communication Services with the worker's Managed Identity (ADR 0009).</summary>
public sealed class AcsEmailSender(EmailClient client, EmailOptions options, ILogger<AcsEmailSender> logger) : IEmailSender
{
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromMinutes(1);

    public async Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct)
    {
        var message = new EmailMessage(
            options.SenderAddress,
            new EmailRecipients([new EmailAddress(email.To)]),
            new EmailContent(email.Subject) { PlainText = email.PlainText, Html = email.Html })
        {
            UserEngagementTrackingDisabled = true
        };

        foreach (var (name, value) in email.Headers)
        {
            message.Headers.Add(name, value);
        }

        try
        {
            // Started: ACS has accepted it. Polling for the final status would spend the status-call quota for nothing.
            await client.SendAsync(WaitUntil.Started, message, ct);
            return EmailSendResult.Sent;
        }
        catch (RequestFailedException ex) when (ex.Status == 429)
        {
            return EmailSendResult.RateLimited(ReadRetryAfter(ex) ?? DefaultRetryAfter);
        }
        catch (RequestFailedException ex) when (ex.Status is 400 or 422)
        {
            logger.LogWarning("ACS rejected an alert email: {ErrorCode}.", ex.ErrorCode);
            return EmailSendResult.Rejected;
        }
        catch (RequestFailedException ex)
        {
            logger.LogWarning("ACS failed to accept an alert email: {Status} {ErrorCode}.", ex.Status, ex.ErrorCode);
            return EmailSendResult.Failed;
        }
    }

    private static TimeSpan? ReadRetryAfter(RequestFailedException ex)
    {
        var response = ex.GetRawResponse();
        if (response is not null
            && response.Headers.TryGetValue("Retry-After", out var value)
            && int.TryParse(value, out var seconds)
            && seconds > 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        return null;
    }
}

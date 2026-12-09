using Microsoft.Extensions.Logging;

namespace Yuzuy.Application.Alerts.Email;

public sealed record EmailBatchResult(int Claimed, int Sent, TimeSpan? RateLimitedFor);

/// <summary>
/// Sends one batch of pending alert emails, paced to stay under the ACS limits (30 a minute, 100 an hour per
/// subscription for a custom domain, ADR 0009). The worker calls it in a loop.
/// </summary>
public sealed class EmailOutboxProcessor(
    IEmailOutbox outbox,
    IEmailSender sender,
    EmailAlertComposer composer,
    TimeProvider clock,
    ILogger<EmailOutboxProcessor> logger)
{
    public const int BatchSize = 25;
    public const int MaxAttempts = 5;

    /// <summary>25 a minute: under the 30-a-minute limit with room for retries.</summary>
    public static readonly TimeSpan SendSpacing = TimeSpan.FromSeconds(2.4);

    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    public async Task<EmailBatchResult> ProcessBatchAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var expired = await outbox.RemoveCreatedBeforeAsync(now - MaxAge, ct);
        if (expired > 0)
        {
            logger.LogWarning("Dropped {Count} alert email(s) older than {Hours} h without sending them.", expired, MaxAge.TotalHours);
        }

        var claimed = await outbox.ClaimDueAsync(BatchSize, now, now + Lease, ct);
        var sent = 0;

        for (var i = 0; i < claimed.Count; i++)
        {
            var email = claimed[i];
            if (!email.ShouldSend)
            {
                await outbox.RemoveAsync(email.Id, ct);
                continue;
            }

            EmailSendResult result;
            try
            {
                result = await sender.SendAsync(composer.Compose(email), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Sending alert email {EmailId} to user {UserId} threw.", email.Id, email.UserId);
                result = EmailSendResult.Failed;
            }

            switch (result.Status)
            {
                case EmailSendStatus.Sent:
                    await outbox.RemoveAsync(email.Id, ct);
                    sent++;
                    logger.LogInformation(
                        "Sent {AlertType} email {EmailId} to user {UserId}.", email.AlertType, email.Id, email.UserId);
                    await Task.Delay(SendSpacing, clock, ct);
                    break;

                case EmailSendStatus.RateLimited:
                    // Hand this one and the rest of the batch back untouched; they go out once the limit resets.
                    var retryAt = clock.GetUtcNow() + (result.RetryAfter ?? TimeSpan.FromMinutes(1));
                    for (var j = i; j < claimed.Count; j++)
                    {
                        await outbox.RetryLaterAsync(claimed[j].Id, claimed[j].Attempts, retryAt, ct);
                    }

                    logger.LogWarning("Email provider rate limit hit; pausing alert emails until {RetryAt}.", retryAt);
                    return new EmailBatchResult(claimed.Count, sent, retryAt - clock.GetUtcNow());

                case EmailSendStatus.Rejected:
                    await outbox.RemoveAsync(email.Id, ct);
                    logger.LogWarning("Email provider rejected alert email {EmailId} for user {UserId}.", email.Id, email.UserId);
                    break;

                default:
                    var attempts = email.Attempts + 1;
                    if (attempts >= MaxAttempts)
                    {
                        await outbox.RemoveAsync(email.Id, ct);
                        logger.LogWarning(
                            "Gave up on alert email {EmailId} for user {UserId} after {Attempts} attempts.",
                            email.Id,
                            email.UserId,
                            attempts);
                    }
                    else
                    {
                        await outbox.RetryLaterAsync(email.Id, attempts, clock.GetUtcNow() + Backoff(attempts), ct);
                    }

                    break;
            }
        }

        return new EmailBatchResult(claimed.Count, sent, null);
    }

    /// <summary>1, 2, 4, 8 minutes.</summary>
    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(Math.Pow(2, attempts - 1));
}

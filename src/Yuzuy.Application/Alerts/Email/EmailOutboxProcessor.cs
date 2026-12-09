using Microsoft.Extensions.Logging;

namespace Yuzuy.Application.Alerts.Email;

public sealed record EmailBatchResult(int Claimed, int Sent, TimeSpan? RateLimitedFor);

/// <summary>
/// Sends one batch of pending alert emails, paced to stay under the ACS limits (30 a minute, 100 an hour per
/// subscription for a custom domain, ADR 0009). The worker calls it in a loop; each worker replica runs its own.
/// </summary>
public sealed class EmailOutboxProcessor(
    IEmailOutbox outbox,
    IEmailSender sender,
    EmailAlertComposer composer,
    TimeProvider clock,
    ILogger<EmailOutboxProcessor> logger)
{
    /// <summary>About a minute of sending, well inside <see cref="Lease"/>.</summary>
    public const int BatchSize = 12;

    public const int MaxAttempts = 5;

    /// <summary>12 a minute per replica, 24 with the two worker replicas Bicep allows: under the 30-a-minute limit.</summary>
    public static readonly TimeSpan SendSpacing = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    /// <summary>Stop sending this long before the lease ends: one slow send (ACS client timeout 30 s) must still fit.</summary>
    public static readonly TimeSpan LeaseSafetyMargin = TimeSpan.FromSeconds(45);

    public async Task<EmailBatchResult> ProcessBatchAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var expired = await outbox.RemoveCreatedBeforeAsync(now - MaxAge, ct);
        if (expired > 0)
        {
            logger.LogWarning("Dropped {Count} alert email(s) older than {Hours} h without sending them.", expired, MaxAge.TotalHours);
        }

        var lease = now + Lease;
        var claimed = await outbox.ClaimDueAsync(BatchSize, now, lease, ct);
        var sent = 0;

        for (var i = 0; i < claimed.Count; i++)
        {
            var email = claimed[i];

            // Past this point another replica may claim the rows again; give them back rather than risk a duplicate.
            if (clock.GetUtcNow() >= lease - LeaseSafetyMargin)
            {
                await HandBackAsync(claimed, i, clock.GetUtcNow(), lease);
                break;
            }

            if (!email.ShouldSend)
            {
                await outbox.RemoveAsync(email.Id, lease, CancellationToken.None);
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

            // From here on, CancellationToken.None: once ACS has the email, a shutdown must not leave the row behind
            // to be sent again.
            switch (result.Status)
            {
                case EmailSendStatus.Sent:
                    await outbox.RemoveAsync(email.Id, lease, CancellationToken.None);
                    sent++;
                    logger.LogInformation(
                        "Sent {AlertType} email {EmailId} to user {UserId}.", email.AlertType, email.Id, email.UserId);
                    if (i < claimed.Count - 1)
                    {
                        await Task.Delay(SendSpacing, clock, ct);
                    }

                    break;

                case EmailSendStatus.RateLimited:
                    var retryAt = clock.GetUtcNow() + (result.RetryAfter ?? TimeSpan.FromMinutes(1));
                    await HandBackAsync(claimed, i, retryAt, lease);
                    logger.LogWarning("Email provider rate limit hit; pausing alert emails until {RetryAt}.", retryAt);
                    return new EmailBatchResult(claimed.Count, sent, retryAt - clock.GetUtcNow());

                case EmailSendStatus.Rejected:
                    await outbox.RemoveAsync(email.Id, lease, CancellationToken.None);
                    logger.LogWarning("Email provider rejected alert email {EmailId} for user {UserId}.", email.Id, email.UserId);
                    break;

                default:
                    var attempts = email.Attempts + 1;
                    if (attempts >= MaxAttempts)
                    {
                        await outbox.RemoveAsync(email.Id, lease, CancellationToken.None);
                        logger.LogWarning(
                            "Gave up on alert email {EmailId} for user {UserId} after {Attempts} attempts.",
                            email.Id,
                            email.UserId,
                            attempts);
                    }
                    else
                    {
                        await outbox.RetryLaterAsync(
                            email.Id, attempts, clock.GetUtcNow() + Backoff(attempts), lease, CancellationToken.None);
                    }

                    break;
            }
        }

        return new EmailBatchResult(claimed.Count, sent, null);
    }

    /// <summary>1, 2, 4, 8 minutes.</summary>
    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(Math.Pow(2, attempts - 1));

    /// <summary>Releases the rows from <paramref name="from"/> on, untouched, to be retried at <paramref name="retryAt"/>.</summary>
    private async Task HandBackAsync(IReadOnlyList<ClaimedEmail> claimed, int from, DateTimeOffset retryAt, DateTimeOffset lease)
    {
        for (var j = from; j < claimed.Count; j++)
        {
            await outbox.RetryLaterAsync(claimed[j].Id, claimed[j].Attempts, retryAt, lease, CancellationToken.None);
        }
    }
}

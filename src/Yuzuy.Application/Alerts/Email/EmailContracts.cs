namespace Yuzuy.Application.Alerts.Email;

/// <summary>Settings for alert emails (section <c>Email</c>).</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>ACS endpoint (<c>https://&lt;name&gt;.communication.azure.com</c>). Empty: emails are only logged.</summary>
    public string? AcsEndpoint { get; set; }

    public string SenderAddress { get; set; } = "alertas@getyuzuy.com";

    public string WebAppBaseUrl { get; set; } = "https://app.getyuzuy.com";

    public string ApiBaseUrl { get; set; } = "https://api.getyuzuy.com";
}

public sealed record OutgoingEmail(
    string To,
    string Subject,
    string PlainText,
    string Html,
    IReadOnlyDictionary<string, string> Headers);

public enum EmailSendStatus
{
    Sent,

    /// <summary>The provider asked us to slow down; retry after <see cref="EmailSendResult.RetryAfter"/>.</summary>
    RateLimited,

    /// <summary>Transient failure; worth retrying.</summary>
    Failed,

    /// <summary>The provider refused this email (bad address, invalid content); retrying won't help.</summary>
    Rejected
}

public sealed record EmailSendResult(EmailSendStatus Status, TimeSpan? RetryAfter = null)
{
    public static readonly EmailSendResult Sent = new(EmailSendStatus.Sent);
    public static readonly EmailSendResult Failed = new(EmailSendStatus.Failed);
    public static readonly EmailSendResult Rejected = new(EmailSendStatus.Rejected);

    public static EmailSendResult RateLimited(TimeSpan retryAfter) => new(EmailSendStatus.RateLimited, retryAfter);
}

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct);
}

/// <summary>An outbox row claimed for sending, with what we know about its recipient right now.</summary>
public sealed record ClaimedEmail(
    Guid Id,
    Guid UserId,
    Guid TeamId,
    Guid MonitorId,
    Guid? IncidentId,
    string AlertType,
    string MonitorName,
    string? Severity,
    string? ErrorSummary,
    int? SslDaysRemaining,
    DateTimeOffset OccurredAtUtc,
    int Attempts,
    string? RecipientEmail,
    string? RecipientTimeZone,
    string? RecipientLanguage,
    bool RecipientWantsEmail,
    bool RecipientIsMember)
{
    public bool ShouldSend => RecipientWantsEmail && RecipientIsMember && !string.IsNullOrWhiteSpace(RecipientEmail);
}

public interface IEmailOutbox
{
    /// <summary>Takes up to <paramref name="max"/> due rows so no other worker replica sends them until the lease ends.</summary>
    Task<IReadOnlyList<ClaimedEmail>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct);

    /// <summary>
    /// Removes a row that was sent, rejected, or is no longer wanted, only while this caller still holds it
    /// (<paramref name="leaseUntilUtc"/> from the claim): a row another replica re-claimed is left alone.
    /// </summary>
    Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct);

    /// <summary>Releases a row to be tried again at <paramref name="nextAttemptAtUtc"/>, only while this caller holds it.</summary>
    Task RetryLaterAsync(
        Guid id,
        int attempts,
        DateTimeOffset nextAttemptAtUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct);

    /// <summary>Drops rows created before <paramref name="createdBeforeUtc"/>: a day-old alert is noise.</summary>
    Task<int> RemoveCreatedBeforeAsync(DateTimeOffset createdBeforeUtc, CancellationToken ct);
}

/// <summary>Opaque, non-expiring tokens for the unsubscribe link: they identify a user and can only turn email alerts off.</summary>
public interface IEmailUnsubscribeTokens
{
    string Create(Guid userId);

    bool TryRead(string? token, out Guid userId);
}

namespace Yuzuy.Domain.Notifications;

public enum AlertChannelKind
{
    Discord,
    Slack,
    Webhook
}

/// <summary>Where a team's alerts also go, besides each member's push and email.</summary>
public sealed class AlertChannel
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid TeamId { get; init; }

    public AlertChannelKind Kind { get; init; }

    public required string Name { get; init; }

    /// <summary>Whoever has the URL can post to the channel, so it is a credential and never leaves the backend.</summary>
    public required string EncryptedUrl { get; init; }

    /// <summary>Host of the URL, the only part of it that is shown.</summary>
    public required string Host { get; init; }

    /// <summary>Generic webhooks only: key that signs each request, shown once.</summary>
    public string? EncryptedSigningSecret { get; init; }

    /// <summary>Language of its messages: a channel has no reader to take it from.</summary>
    public required string Language { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset? LastSentAtUtc { get; init; }

    /// <summary>Why the last delivery failed; null when it worked.</summary>
    public string? LastError { get; init; }

    /// <summary>Set when the other side says the URL is gone. Nothing is sent until a test works again.</summary>
    public DateTimeOffset? DisabledAtUtc { get; init; }
}

/// <summary>One alert waiting to be sent to one channel. Same life cycle as <see cref="EmailOutboxMessage"/>.</summary>
public sealed class ChannelOutboxMessage
{
    /// <summary>Also the <c>webhook-id</c>, equal in every retry, so receivers can drop duplicates.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid ChannelId { get; init; }

    public Guid MonitorId { get; init; }

    public Guid? IncidentId { get; init; }

    public required string AlertType { get; init; }

    public required string MonitorName { get; init; }

    public string? Severity { get; init; }

    public string? ErrorSummary { get; init; }

    public int? SslDaysRemaining { get; init; }

    public DateTimeOffset OccurredAtUtc { get; init; }

    public int Attempts { get; set; }

    public DateTimeOffset NextAttemptAtUtc { get; set; }

    public DateTimeOffset? LockedUntilUtc { get; set; }
}

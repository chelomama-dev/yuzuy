using Yuzuy.Domain.Notifications;

namespace Yuzuy.Application.Alerts.Channels;

/// <summary>A request ready to send. The URL is a credential: never log it.</summary>
public sealed record ChannelRequest(
    AlertChannelKind Kind,
    Uri Url,
    string JsonBody,
    IReadOnlyDictionary<string, string> Headers)
{
    // A record prints every property by default.
    public override string ToString() => $"ChannelRequest {{ Kind = {Kind} }}";
}

public enum ChannelSendStatus
{
    Sent,

    /// <summary>The other side asked us to slow down; retry after <see cref="ChannelSendResult.RetryAfter"/>.</summary>
    RateLimited,

    /// <summary>Worth retrying.</summary>
    Failed,

    /// <summary>The URL no longer works and won't again: the webhook was deleted.</summary>
    Gone
}

/// <param name="Error"><c>HTTP 404</c> or one of <see cref="ChannelErrors"/>, never what the server answered.</param>
public sealed record ChannelSendResult(ChannelSendStatus Status, string? Error = null, TimeSpan? RetryAfter = null)
{
    public static readonly ChannelSendResult Sent = new(ChannelSendStatus.Sent);
}

/// <summary>Codes the clients translate, so add new ones to <c>web/src/i18n</c> too.</summary>
public static class ChannelErrors
{
    public const string BlockedAddress = "blocked_address";
    public const string Tls = "tls";
    public const string Timeout = "timeout";
    public const string Connection = "connection";

    /// <summary>The stored URL can't be decrypted.</summary>
    public const string Unreadable = "unreadable";
}

public interface IChannelSender
{
    /// <summary>Expected failures come back in the result, not as exceptions.</summary>
    Task<ChannelSendResult> SendAsync(ChannelRequest request, CancellationToken ct);
}

/// <summary>An outbox row claimed for sending, with its channel.</summary>
public sealed record ClaimedChannelAlert(ChannelOutboxMessage Message, AlertChannel Channel);

public interface IChannelOutbox
{
    /// <summary>Takes up to <paramref name="max"/> due rows, oldest first, so no other replica sends them until the lease ends.</summary>
    Task<IReadOnlyList<ClaimedChannelAlert>> ClaimDueAsync(
        int max, DateTimeOffset nowUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct);

    /// <summary>Only while this caller holds the row (<paramref name="leaseUntilUtc"/> from the claim).</summary>
    Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct);

    /// <inheritdoc cref="RemoveAsync"/>
    Task RetryLaterAsync(
        Guid id, int attempts, DateTimeOffset nextAttemptAtUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct);

    /// <summary>Drops alerts older than <paramref name="occurredBeforeUtc"/>: a day-old alert is noise.</summary>
    Task<int> RemoveOccurredBeforeAsync(DateTimeOffset occurredBeforeUtc, CancellationToken ct);
}

public interface IAlertChannelRepository
{
    Task<IReadOnlyList<AlertChannel>> ListAsync(Guid teamId, CancellationToken ct);

    Task<AlertChannel?> GetAsync(Guid teamId, Guid channelId, CancellationToken ct);

    Task<int> CountAsync(Guid teamId, CancellationToken ct);

    Task AddAsync(AlertChannel channel, CancellationToken ct);

    Task<bool> DeleteAsync(Guid teamId, Guid channelId, CancellationToken ct);

    /// <summary>It works: clears the last error and turns it back on.</summary>
    Task SetSentAsync(Guid channelId, DateTimeOffset sentAtUtc, CancellationToken ct);

    Task SetErrorAsync(Guid channelId, string error, CancellationToken ct);

    /// <summary>Turns it off and drops what was waiting for it.</summary>
    Task DisableAsync(Guid channelId, string error, DateTimeOffset nowUtc, CancellationToken ct);
}

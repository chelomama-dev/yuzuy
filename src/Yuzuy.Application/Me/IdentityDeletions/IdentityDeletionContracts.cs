namespace Yuzuy.Application.Me.IdentityDeletions;

/// <summary>The identity provider's user directory (Entra External ID through Microsoft Graph).</summary>
public interface IIdentityDirectory
{
    /// <summary>
    /// Deletes the user for good. Returns when the user is gone, including when it was already gone; throws when
    /// it must be tried again later.
    /// </summary>
    Task DeleteUserAsync(Guid entraOid, CancellationToken ct);
}

public sealed record ClaimedIdentityDeletion(Guid Id, string EntraOid, int Attempts);

/// <summary>Outbox of identity users to delete (ADR 0011).</summary>
public interface IIdentityDeletionQueue
{
    /// <summary>Adds the request to the current unit of work: it is saved with the account deletion.</summary>
    void Enqueue(string entraOid, DateTimeOffset nowUtc);

    /// <summary>Takes up to <paramref name="max"/> due rows so no other worker replica handles them until the lease ends.</summary>
    Task<IReadOnlyList<ClaimedIdentityDeletion>> ClaimDueAsync(
        int max,
        DateTimeOffset nowUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct);

    /// <summary>Removes a finished row, only while this caller still holds it.</summary>
    Task RemoveAsync(Guid id, DateTimeOffset leaseUntilUtc, CancellationToken ct);

    /// <summary>Releases a row to be tried again at <paramref name="nextAttemptAtUtc"/>, only while this caller holds it.</summary>
    Task RetryLaterAsync(
        Guid id,
        int attempts,
        DateTimeOffset nextAttemptAtUtc,
        DateTimeOffset leaseUntilUtc,
        CancellationToken ct);
}

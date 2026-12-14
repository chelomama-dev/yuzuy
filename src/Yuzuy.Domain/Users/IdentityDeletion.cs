namespace Yuzuy.Domain.Users;

/// <summary>
/// An Entra External ID user waiting to be deleted through Microsoft Graph (ADR 0011). Written in the same
/// transaction that deletes the account, so the request is never lost, and removed once Graph confirms it.
/// </summary>
public sealed class IdentityDeletion
{
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>The Entra <c>oid</c>, which is the user's <c>id</c> in Graph.</summary>
    public required string EntraOid { get; init; }

    public DateTimeOffset RequestedAtUtc { get; init; }

    public int Attempts { get; set; }

    public DateTimeOffset NextAttemptAtUtc { get; set; }

    public DateTimeOffset? LockedUntilUtc { get; set; }
}

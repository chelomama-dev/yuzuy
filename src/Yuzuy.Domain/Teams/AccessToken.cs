namespace Yuzuy.Domain.Teams;

/// <summary>
/// Lets a script, a CI job or an agent act for one member in one team. It belongs to the membership, so it goes away
/// when the member leaves, and when the team or the account is deleted.
/// </summary>
public sealed class AccessToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TeamId { get; init; }

    public Guid UserId { get; init; }

    public required string Name { get; init; }

    public AccessTokenScope Scope { get; init; }

    /// <summary>Only the hash is stored: the token itself is shown once, when it is created.</summary>
    public required byte[] TokenHash { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; init; }

    /// <summary>Approximate, to avoid a write per request. See <c>AccessTokenAuthenticator</c>.</summary>
    public DateTimeOffset? LastUsedAtUtc { get; init; }
}

public enum AccessTokenScope
{
    Read,
    Write
}

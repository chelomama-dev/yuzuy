namespace Yuzuy.Application.Common;

public sealed record CallerIdentity(
    string EntraOid,
    string? Email,
    string? DisplayName);

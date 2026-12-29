using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Yuzuy.Application.Alerts.Email;

namespace Yuzuy.Infrastructure.Security;

/// <summary>
/// The user id, protected with the shared Data Protection key ring under its own purpose, so these tokens can't be
/// swapped with monitor secrets. Rotated keys stay in the ring and still unprotect, so old emails keep working.
/// <see cref="IDataProtector.Protect(byte[])"/> output as string is already base64url, so it is URL-safe.
/// </summary>
public sealed class DataProtectionUnsubscribeTokens(IDataProtectionProvider provider) : IEmailUnsubscribeTokens
{
    // Never change this purpose: every unsubscribe link already sent would stop working
    private readonly IDataProtector _protector = provider.CreateProtector("Yuzuy.EmailUnsubscribe.v1");

    public string Create(Guid userId) => _protector.Protect(userId.ToString("N"));

    public bool TryRead(string? token, out Guid userId)
    {
        userId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(token) || token.Length > 1024)
        {
            return false;
        }

        try
        {
            return Guid.TryParseExact(_protector.Unprotect(token), "N", out userId);
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

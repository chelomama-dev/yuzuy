using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Yuzuy.Application.Common;

namespace Yuzuy.Infrastructure.Security;

public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Yuzuy.MonitorSecrets.v1");

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public bool TryUnprotect(string ciphertext, [NotNullWhen(true)] out string? plaintext)
    {
        try
        {
            plaintext = _protector.Unprotect(ciphertext);
            return true;
        }
        catch (CryptographicException)
        {
            plaintext = null;
            return false;
        }
    }
}

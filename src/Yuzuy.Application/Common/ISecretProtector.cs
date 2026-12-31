using System.Diagnostics.CodeAnalysis;

namespace Yuzuy.Application.Common;

/// <summary>Encrypts monitor headers and bodies, ping tokens and alert channel URLs at rest. Never log what it returns from or takes in plaintext.</summary>
public interface ISecretProtector
{
    string Protect(string plaintext);

    /// <summary>False when the ciphertext was tampered with or its key is no longer available.</summary>
    bool TryUnprotect(string ciphertext, [NotNullWhen(true)] out string? plaintext);
}

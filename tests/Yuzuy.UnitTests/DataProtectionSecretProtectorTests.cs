using Microsoft.AspNetCore.DataProtection;
using Yuzuy.Infrastructure.Security;

namespace Yuzuy.UnitTests;

public sealed class DataProtectionSecretProtectorTests
{
    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    [Theory]
    [InlineData("Bearer secret-token")]
    [InlineData("")]
    [InlineData("contraseña ñ 🔐")]
    public void Protect_ThenUnprotect_ReturnsTheOriginal(string plaintext)
    {
        var ciphertext = _protector.Protect(plaintext);

        Assert.True(_protector.TryUnprotect(ciphertext, out var roundTripped));
        Assert.Equal(plaintext, roundTripped);
    }

    [Fact]
    public void Protect_DoesNotContainThePlaintextAndIsNotDeterministic()
    {
        var first = _protector.Protect("secret-token");
        var second = _protector.Protect("secret-token");

        Assert.DoesNotContain("secret-token", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void TryUnprotect_TamperedOrForeignCiphertext_ReturnsFalse()
    {
        var other = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

        Assert.False(_protector.TryUnprotect("not-a-ciphertext", out _));
        Assert.False(_protector.TryUnprotect(other.Protect("secret"), out _));
    }
}

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Yuzuy.Application.AccessTokens;

/// <summary>256 random bits in base64url behind a fixed prefix, which lets secret scanners recognise a leaked one.</summary>
public static class AccessTokenSecret
{
    public const string Prefix = "yzy_";

    private const int RandomBytes = 32;
    private static readonly int Length = Prefix.Length + Base64Url.GetEncodedLength(RandomBytes);

    public static string Create() => Prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));

    public static bool IsWellFormed(string token) =>
        token.Length == Length
        && token.StartsWith(Prefix, StringComparison.Ordinal)
        && Base64Url.IsValid(token.AsSpan(Prefix.Length));

    /// <summary>A plain hash is enough: the token is random, so there is nothing to guess from a dictionary.</summary>
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}

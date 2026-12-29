using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Yuzuy.Application.Heartbeats;

/// <summary>128 random bits in base64url. It can only ping its heartbeat.</summary>
public static class PingToken
{
    public const int Length = 22;

    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

    /// <summary>A plain hash is enough: the token is random, so there is nothing to guess from a dictionary.</summary>
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}

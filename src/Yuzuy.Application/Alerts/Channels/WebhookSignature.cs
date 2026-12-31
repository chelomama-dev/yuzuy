using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Yuzuy.Application.Alerts.Channels;

/// <summary>
/// Signs generic webhooks as Standard Webhooks (standardwebhooks.com) says, so receivers can check them with an
/// existing library instead of code of their own.
/// </summary>
public static class WebhookSignature
{
    private const string SecretPrefix = "whsec_";

    public static string CreateSecret() => SecretPrefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static IReadOnlyDictionary<string, string> Headers(string secret, Guid id, DateTimeOffset sentAt, string body)
    {
        var timestamp = sentAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var key = Convert.FromBase64String(secret[SecretPrefix.Length..]);
        var signature = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}"));
        return new Dictionary<string, string>
        {
            ["webhook-id"] = id.ToString(),
            ["webhook-timestamp"] = timestamp,
            ["webhook-signature"] = $"v1,{Convert.ToBase64String(signature)}"
        };
    }
}

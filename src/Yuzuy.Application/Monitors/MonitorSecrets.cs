using System.Text.Encodings.Web;
using System.Text.Json;
using Yuzuy.Application.Common;

namespace Yuzuy.Application.Monitors;

/// <summary>Moves headers and body in and out of their encrypted columns.</summary>
public sealed class MonitorSecrets(ISecretProtector protector)
{
    // The default encoder writes characters such as '<' as six. This JSON is only ever encrypted, never put in HTML.
    private static readonly JsonSerializerOptions CompactJson = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public void SetHeaders(Monitor monitor, IReadOnlyDictionary<string, string> headers)
    {
        monitor.HeaderNamesJson = JsonSerializer.Serialize(headers.Keys);
        monitor.EncryptedHeaders = headers.Count == 0 ? null : protector.Protect(JsonSerializer.Serialize(headers, CompactJson));
    }

    public void SetBody(Monitor monitor, string? body)
    {
        monitor.HasBody = body is not null;
        monitor.EncryptedBody = body is null ? null : protector.Protect(body);
    }

    /// <summary>False when the secrets can't be decrypted (key ring lost or row tampered with).</summary>
    public bool TryGet(Monitor monitor, out IReadOnlyDictionary<string, string> headers, out string? body)
    {
        headers = new Dictionary<string, string>();
        body = null;

        if (monitor.EncryptedHeaders is not null)
        {
            if (!protector.TryUnprotect(monitor.EncryptedHeaders, out var json))
            {
                return false;
            }

            headers = JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
        }

        return monitor.EncryptedBody is null || protector.TryUnprotect(monitor.EncryptedBody, out body);
    }

    public static IReadOnlyList<string> GetHeaderNames(Monitor monitor) =>
        JsonSerializer.Deserialize<List<string>>(monitor.HeaderNamesJson)!;
}

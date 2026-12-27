using System.Text;
using System.Text.Json;

namespace Yuzuy.Domain.Incidents;

/// <summary>
/// Response-only HTTP snapshot stored for incident diffing. Never stores monitor request headers or bodies.
/// </summary>
public sealed class ResponseSnapshot
{
    /// <summary>Maximum UTF-8 byte length stored for response bodies (16 KiB).</summary>
    public const int MaxBodyBytes = 16 * 1024;

    /// <summary>Maximum length of <see cref="HeadersJson"/>. Headers that don't fit are left out.</summary>
    public const int MaxHeadersJsonLength = 8 * 1024;

    public DateTimeOffset CapturedAtUtc { get; init; }

    public int? HttpStatusCode { get; init; }

    /// <summary>JSON object of response headers, or "{}" when none were received.</summary>
    public string HeadersJson { get; init; } = "{}";

    public string Body { get; init; } = string.Empty;

    public bool BodyTruncated { get; init; }

    public static ResponseSnapshot Create(
        DateTimeOffset capturedAtUtc,
        int? httpStatusCode,
        IReadOnlyDictionary<string, string> headers,
        string? body)
    {
        var (truncatedBody, wasTruncated) = TruncateUtf8(body, MaxBodyBytes);
        return new ResponseSnapshot
        {
            CapturedAtUtc = capturedAtUtc,
            HttpStatusCode = httpStatusCode,
            HeadersJson = SerializeHeaders(headers),
            Body = truncatedBody,
            BodyTruncated = wasTruncated
        };
    }

    private static string SerializeHeaders(IReadOnlyDictionary<string, string> headers)
    {
        var json = new StringBuilder("{");
        foreach (var (name, value) in headers)
        {
            // Escaping can make a value several times longer, so what counts is the serialized length.
            var entry = $"{JsonSerializer.Serialize(name)}:{JsonSerializer.Serialize(value)}";
            if (json.Length + entry.Length + 2 > MaxHeadersJsonLength)
            {
                continue;
            }

            if (json.Length > 1)
            {
                json.Append(',');
            }

            json.Append(entry);
        }

        return json.Append('}').ToString();
    }

    public ResponseSnapshot Clone() => new()
    {
        CapturedAtUtc = CapturedAtUtc,
        HttpStatusCode = HttpStatusCode,
        HeadersJson = HeadersJson,
        Body = Body,
        BodyTruncated = BodyTruncated
    };

    /// <summary>
    /// Truncates <paramref name="text"/> so its UTF-8 encoding fits within <paramref name="maxBytes"/> without
    /// splitting multi-byte UTF-8 sequences or UTF-16 surrogate pairs.
    /// </summary>
    public static (string Value, bool Truncated) TruncateUtf8(string? text, int maxBytes = MaxBodyBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);

        if (string.IsNullOrEmpty(text))
        {
            return (string.Empty, false);
        }

        if (Encoding.UTF8.GetByteCount(text) <= maxBytes)
        {
            return (text, false);
        }

        var byteCount = 0;
        var charCount = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var runeBytes = rune.Utf8SequenceLength;
            if (byteCount + runeBytes > maxBytes)
            {
                break;
            }

            byteCount += runeBytes;
            charCount += rune.Utf16SequenceLength;
        }

        return (text[..charCount], true);
    }
}

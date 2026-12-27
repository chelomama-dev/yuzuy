using System.Text;
using System.Text.Json;
using Yuzuy.Domain.Incidents;
using Yuzuy.Domain.Monitors;

namespace Yuzuy.UnitTests;

public sealed class IncidentDomainTests
{
    [Fact]
    public void TruncateUtf8_ShortText_ReturnsOriginalUnchanged()
    {
        var (value, truncated) = ResponseSnapshot.TruncateUtf8("{\"status\":\"ok\"}");

        Assert.Equal("{\"status\":\"ok\"}", value);
        Assert.False(truncated);
    }

    [Fact]
    public void TruncateUtf8_ExactLimit_DoesNotTruncate()
    {
        var exact = new string('a', ResponseSnapshot.MaxBodyBytes);

        var (value, truncated) = ResponseSnapshot.TruncateUtf8(exact);

        Assert.Equal(ResponseSnapshot.MaxBodyBytes, Encoding.UTF8.GetByteCount(value));
        Assert.False(truncated);
    }

    [Fact]
    public void TruncateUtf8_ExceedsLimit_TruncatesTo16KiB()
    {
        var oversized = new string('x', ResponseSnapshot.MaxBodyBytes + 500);

        var (value, truncated) = ResponseSnapshot.TruncateUtf8(oversized);

        Assert.Equal(ResponseSnapshot.MaxBodyBytes, Encoding.UTF8.GetByteCount(value));
        Assert.True(truncated);
    }

    [Fact]
    public void TruncateUtf8_MultiByteCharactersAndEmojis_NeverSplitsSequence()
    {
        // 3-byte euro sign + 4-byte emoji (UTF-16 surrogate pair)
        var prefix = new string('a', ResponseSnapshot.MaxBodyBytes - 2);
        var withEuro = prefix + "€"; // 16382 + 3 = 16385 > 16384
        var withEmoji = prefix + "🚀"; // 16382 + 4 = 16386 > 16384

        var (euroResult, euroTruncated) = ResponseSnapshot.TruncateUtf8(withEuro);
        var (emojiResult, emojiTruncated) = ResponseSnapshot.TruncateUtf8(withEmoji);

        Assert.Equal(prefix, euroResult);
        Assert.True(euroTruncated);
        Assert.True(Encoding.UTF8.GetByteCount(euroResult) <= ResponseSnapshot.MaxBodyBytes);

        Assert.Equal(prefix, emojiResult);
        Assert.True(emojiTruncated);
        Assert.True(Encoding.UTF8.GetByteCount(emojiResult) <= ResponseSnapshot.MaxBodyBytes);

        // Ensure valid UTF-16 / UTF-8 round-trip with no replacement chars.
        var roundTripped = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(emojiResult));
        Assert.Equal(emojiResult, roundTripped);
    }

    private static readonly Dictionary<string, string> NoHeaders = [];

    [Fact]
    public void Create_HeadersOverTheLimit_KeepsTheOnesThatFit()
    {
        var headers = new Dictionary<string, string>
        {
            ["content-type"] = "application/json",
            // Within the limit as text, over it once each '<' is escaped as six characters.
            ["x-escaped"] = new string('<', 2000),
            ["x-long"] = new string('x', ResponseSnapshot.MaxHeadersJsonLength),
            ["x-region"] = "west\"europe"
        };

        var snapshot = ResponseSnapshot.Create(DateTimeOffset.UnixEpoch, 200, headers, null);

        Assert.True(snapshot.HeadersJson.Length <= ResponseSnapshot.MaxHeadersJsonLength);
        var stored = JsonSerializer.Deserialize<Dictionary<string, string>>(snapshot.HeadersJson)!;
        Assert.Equal(["content-type", "x-region"], stored.Keys.Order());
        Assert.Equal("west\"europe", stored["x-region"]);
        Assert.Equal("{}", ResponseSnapshot.Create(DateTimeOffset.UnixEpoch, 200, NoHeaders, null).HeadersJson);
    }

    [Fact]
    public void Incident_Transitions_OpenEscalateAcknowledgeResolve()
    {
        var t0 = new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
        var okSnap = ResponseSnapshot.Create(t0.AddMinutes(-1), 200, new Dictionary<string, string> { ["content-type"] = "application/json" }, "{\"ok\":true}");
        var degradedSnap = ResponseSnapshot.Create(t0, 200, NoHeaders, "{\"slow\":true}");
        var downSnap = ResponseSnapshot.Create(t0.AddMinutes(1), 503, NoHeaders, "{\"err\":true}");

        var incident = Incident.Open(Guid.NewGuid(), Guid.NewGuid(), MonitorStatus.Degraded, "Too slow", t0, okSnap, degradedSnap);

        Assert.Equal(IncidentStatus.Open, incident.Status);
        Assert.Equal(MonitorStatus.Degraded, incident.Severity);
        Assert.Equal(200, incident.LastOkSnapshot?.HttpStatusCode);
        Assert.Equal(200, incident.FailureSnapshot?.HttpStatusCode);

        // Escalate Degraded -> Down
        Assert.True(incident.EscalateToDown("HTTP 503", downSnap));
        Assert.Equal(MonitorStatus.Down, incident.Severity);
        Assert.Equal("HTTP 503", incident.ErrorSummary);
        Assert.Equal(503, incident.FailureSnapshot?.HttpStatusCode);

        // Second escalation is a no-op
        Assert.False(incident.EscalateToDown("HTTP 500", downSnap));

        // Acknowledge is idempotent on open incident
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        Assert.True(incident.TryAcknowledge(user1, t0.AddMinutes(2)));
        Assert.Equal(user1, incident.AcknowledgedByUserId);
        Assert.Equal(t0.AddMinutes(2), incident.AcknowledgedAtUtc);

        Assert.True(incident.TryAcknowledge(user2, t0.AddMinutes(3)));
        Assert.Equal(user1, incident.AcknowledgedByUserId);
        Assert.Equal(t0.AddMinutes(2), incident.AcknowledgedAtUtc);

        // Resolve
        Assert.True(incident.Resolve(t0.AddMinutes(5)));
        Assert.Equal(IncidentStatus.Resolved, incident.Status);
        Assert.Equal(t0.AddMinutes(5), incident.ResolvedAtUtc);

        // Cannot acknowledge or resolve again
        Assert.False(incident.TryAcknowledge(user2, t0.AddMinutes(6)));
        Assert.False(incident.Resolve(t0.AddMinutes(7)));
    }

    [Fact]
    public void SslExpiryPolicy_AlertsOncePerThreshold_AndResetsOnCertificateRenewal()
    {
        var cert1 = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        var cert2 = new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero);

        // > 14 days: no alert
        Assert.Null(SslExpiryPolicy.EvaluateAlertThreshold(cert1, 20, null, null));

        // Crosses 14 days -> alerts 14
        Assert.Equal(14, SslExpiryPolicy.EvaluateAlertThreshold(cert1, 14, null, null));
        // Still in 14-day bucket (10 days) -> no spam
        Assert.Null(SslExpiryPolicy.EvaluateAlertThreshold(cert1, 10, cert1, 14));

        // Crosses 7 days -> alerts 7
        Assert.Equal(7, SslExpiryPolicy.EvaluateAlertThreshold(cert1, 7, cert1, 14));
        Assert.Null(SslExpiryPolicy.EvaluateAlertThreshold(cert1, 5, cert1, 7));

        // Crosses 1 day -> alerts 1 (and 0 / negative days don't re-alert)
        Assert.Equal(1, SslExpiryPolicy.EvaluateAlertThreshold(cert1, 1, cert1, 7));
        Assert.Null(SslExpiryPolicy.EvaluateAlertThreshold(cert1, 0, cert1, 1));
        Assert.Null(SslExpiryPolicy.EvaluateAlertThreshold(cert1, -1, cert1, 1));

        // Renewed cert (different expiry) with 10 days left -> alerts again for new cert
        Assert.Equal(14, SslExpiryPolicy.EvaluateAlertThreshold(cert2, 10, cert1, 1));
    }
}

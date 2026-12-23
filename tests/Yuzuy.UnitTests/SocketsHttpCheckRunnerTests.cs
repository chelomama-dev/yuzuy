using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Yuzuy.Application.Checks;
using Yuzuy.Infrastructure.Checks;

namespace Yuzuy.UnitTests;

public sealed class SocketsHttpCheckRunnerTests
{
    private static readonly IPAddress OtherLoopback = IPAddress.Parse("127.0.0.2");

    /// <summary>Lets tests reach 127.0.0.1 only; everything else stays blocked.</summary>
    private sealed class OnlyLoopbackPolicy : ICheckAddressPolicy
    {
        public bool IsAllowed(IPAddress address) => address.Equals(IPAddress.Loopback);
    }

    private sealed class AllowAllPolicy : ICheckAddressPolicy
    {
        public bool IsAllowed(IPAddress address) => true;
    }

    private readonly SocketsHttpCheckRunner _runner = new(new OnlyLoopbackPolicy());

    private static CheckRequest Request(
        string url,
        string method = "GET",
        Dictionary<string, string>? headers = null,
        string? body = null,
        int timeoutMs = 5000) => new(url, method, headers ?? [], body, timeoutMs);

    [Theory]
    [InlineData("http://127.0.0.1:9/")]
    [InlineData("http://169.254.169.254/metadata/instance")]
    [InlineData("https://10.0.0.1/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://[::ffff:127.0.0.1]/")]
    [InlineData("http://2130706433/")]
    [InlineData("http://0x7f000001/")]
    [InlineData("http://localhost/")]
    public async Task RunAsync_WithProductionPolicy_BlocksInternalTargets(string url)
    {
        var runner = new SocketsHttpCheckRunner(new PublicAddressPolicy());

        var outcome = await runner.RunAsync(Request(url), CancellationToken.None);

        Assert.True(outcome.IsBlocked);
        Assert.Null(outcome.HttpStatusCode);
        Assert.Contains("Blocked", outcome.Error);
        Assert.DoesNotContain("127.0.0.1", outcome.Error);
    }

    [Fact]
    public async Task RunAsync_LeavesNoTraceOfTheMonitoredUrl()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(200));
        var urls = new ConcurrentBag<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name.StartsWith("System.Net.Http", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => urls.Add(activity.GetTagItem("url.full")?.ToString() ?? "")
        };
        ActivitySource.AddActivityListener(listener);
        var root = server.Url.TrimEnd('/');

        // The control request proves the listener would have seen the check.
        using (var client = new HttpClient())
        {
            await client.GetAsync($"{root}/control");
        }

        var outcome = await _runner.RunAsync(Request($"{root}/hooks/secret-path"), CancellationToken.None);

        Assert.Equal(200, outcome.HttpStatusCode);
        Assert.Contains(urls, url => url.EndsWith("/control", StringComparison.Ordinal));
        Assert.DoesNotContain(urls, url => url.Contains("secret-path", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunAsync_BlockedTarget_NeverOpensASocket()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(200));
        var runner = new SocketsHttpCheckRunner(new PublicAddressPolicy());

        await runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task RunAsync_RedirectToBlockedAddress_IsBlocked()
    {
        await using var target = new LoopbackServer(_ => LoopbackServer.Response(200, "internal"), OtherLoopback);
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(302, "", $"Location: {target.Url}\r\n"));

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.True(outcome.IsBlocked);
        Assert.Null(outcome.HttpStatusCode);
        Assert.Empty(target.Requests);
        Assert.DoesNotContain("internal", outcome.ResponseBody);
    }

    [Fact]
    public async Task RunAsync_PlainHttp_ReturnsResponseAndTimings()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(201, "{\"a\":1}", "X-Test: yes\r\n"));

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Null(outcome.Error);
        Assert.Equal(201, outcome.HttpStatusCode);
        Assert.Equal("{\"a\":1}", outcome.ResponseBody);
        Assert.Equal("yes", outcome.ResponseHeaders["x-test"]);
        Assert.NotNull(outcome.TcpMs);
        Assert.NotNull(outcome.TtfbMs);
        Assert.Null(outcome.DnsMs); // IP literal: nothing to resolve
        Assert.Null(outcome.TlsMs);
        Assert.Null(outcome.SslExpiresAtUtc);
        Assert.True(outcome.TotalMs >= outcome.TcpMs + outcome.TtfbMs);
    }

    [Fact]
    public async Task RunAsync_HostName_MeasuresDns()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(200));
        var runner = new SocketsHttpCheckRunner(new AllowAllPolicy());

        var outcome = await runner.RunAsync(Request(server.Url.Replace("127.0.0.1", "localhost")), CancellationToken.None);

        Assert.Equal(200, outcome.HttpStatusCode);
        Assert.NotNull(outcome.DnsMs);
    }

    [Fact]
    public async Task RunAsync_HostNameWithOneBlockedAddress_IsBlocked()
    {
        // "localhost" resolves to ::1 and/or 127.0.0.1; a policy refusing any of them must refuse the host.
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(200));
        var addresses = await Dns.GetHostAddressesAsync("localhost");
        var runner = new SocketsHttpCheckRunner(new BlockOnePolicy(addresses[^1]));

        var outcome = await runner.RunAsync(Request(server.Url.Replace("127.0.0.1", "localhost")), CancellationToken.None);

        Assert.True(outcome.IsBlocked);
        Assert.Empty(server.Requests);
    }

    private sealed class BlockOnePolicy(IPAddress blocked) : ICheckAddressPolicy
    {
        public bool IsAllowed(IPAddress address) => !address.Equals(blocked);
    }

    [Fact]
    public async Task RunAsync_SendsMethodHeadersAndBody()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(200));

        await _runner.RunAsync(
            Request(
                server.Url,
                "POST",
                new Dictionary<string, string> { ["Authorization"] = "Bearer t", ["Content-Type"] = "application/vnd.x+json" },
                "{\"x\":1}"),
            CancellationToken.None);

        var request = string.Concat(server.Requests);
        Assert.StartsWith("POST / HTTP/1.1", request);
        Assert.Contains("Authorization: Bearer t\r\n", request);
        Assert.Contains("Content-Type: application/vnd.x+json\r\n", request);
        Assert.DoesNotContain("traceparent", request, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RunAsync_SameOriginRedirect_KeepsHeaders()
    {
        await using var server = new LoopbackServer(r => r.StartsWith("GET /final", StringComparison.Ordinal)
            ? LoopbackServer.Response(200, "done")
            : LoopbackServer.Response(302, "", "Location: /final\r\n"));

        var outcome = await _runner.RunAsync(
            Request(server.Url, headers: new Dictionary<string, string> { ["X-Api-Key"] = "k" }),
            CancellationToken.None);

        Assert.Equal("done", outcome.ResponseBody);
        Assert.Contains("X-Api-Key: k", server.Requests[1]);
    }

    [Fact]
    public async Task RunAsync_CrossOriginRedirect_DropsSecretHeaders()
    {
        await using var target = new LoopbackServer(_ => LoopbackServer.Response(200));
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(302, "", $"Location: {target.Url}\r\n"));

        await _runner.RunAsync(
            Request(server.Url, headers: new Dictionary<string, string> { ["X-Api-Key"] = "k", ["Authorization"] = "Bearer t" }),
            CancellationToken.None);

        var request = Assert.Single(target.Requests);
        Assert.DoesNotContain("X-Api-Key", request);
        Assert.DoesNotContain("Bearer", request);
    }

    [Fact]
    public async Task RunAsync_CrossOriginRedirectThatWouldResendTheBody_IsNotFollowed()
    {
        await using var target = new LoopbackServer(_ => LoopbackServer.Response(200));
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(307, "", $"Location: {target.Url}\r\n"));

        var outcome = await _runner.RunAsync(Request(server.Url, "POST", body: "secret"), CancellationToken.None);

        Assert.Equal(307, outcome.HttpStatusCode);
        Assert.Empty(target.Requests);
    }

    [Fact]
    public async Task RunAsync_RedirectLoop_StopsWithError()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(302, "", "Location: /again\r\n"));

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Contains("redirect", outcome.Error);
        Assert.True(server.Requests.Count <= 6);
    }

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://127.0.0.1/")]
    public async Task RunAsync_RedirectToOtherScheme_IsNotFollowed(string location)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(302, "", $"Location: {location}\r\n"));

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Equal(302, outcome.HttpStatusCode);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task RunAsync_UntrustedCertificate_FailsButReportsCertificateMetadata()
    {
        var notAfter = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(45), TimeSpan.Zero);
        await using var server = new LoopbackServer(
            _ => LoopbackServer.Response(200), certificate: LoopbackServer.CreateCertificate(notAfter));

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Contains("certificate", outcome.Error);
        Assert.Null(outcome.HttpStatusCode);
        Assert.Empty(server.Requests);
        Assert.NotNull(outcome.TlsMs);
        Assert.Equal(notAfter, outcome.SslExpiresAtUtc);
        Assert.Equal("CN=yuzuy-test", outcome.SslIssuer);
    }

    [Fact]
    public async Task RunAsync_SlowServer_TimesOut()
    {
        await using var server = new LoopbackServer(_ => string.Empty);

        var outcome = await _runner.RunAsync(Request(server.Url, timeoutMs: 300), CancellationToken.None);

        Assert.Contains("timed out", outcome.Error);
        Assert.InRange(outcome.TotalMs, 250, 4000);
        Assert.NotNull(outcome.TcpMs);
    }

    [Fact]
    public async Task RunAsync_CallerCancels_Throws()
    {
        await using var server = new LoopbackServer(_ => string.Empty);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _runner.RunAsync(Request(server.Url), cts.Token));
    }

    [Fact]
    public async Task RunAsync_ConnectionRefused_ReturnsError()
    {
        string url;
        await using (var server = new LoopbackServer(_ => string.Empty))
        {
            url = server.Url;
        }

        var outcome = await _runner.RunAsync(Request(url), CancellationToken.None);

        Assert.Equal("The connection failed (ConnectionRefused).", outcome.Error);
        Assert.False(outcome.IsBlocked);
    }

    [Fact]
    public async Task RunAsync_UnresolvableHost_ReturnsError()
    {
        var outcome = await _runner.RunAsync(Request("http://does-not-exist.invalid/"), CancellationToken.None);

        Assert.Equal("The host name could not be resolved.", outcome.Error);
    }

    [Fact]
    public async Task RunAsync_HugeBody_IsCapped()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Response(200, new string('x', 2 * 1024 * 1024)));

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Equal(SocketsHttpCheckRunner.MaxBodyBytes, outcome.ResponseBody.Length);
    }

    [Fact]
    public async Task RunAsync_GarbageResponse_ReturnsError()
    {
        await using var server = new LoopbackServer(_ => "not http at all\r\n\r\n");

        var outcome = await _runner.RunAsync(Request(server.Url), CancellationToken.None);

        Assert.Equal("The server sent an invalid HTTP response or closed the connection.", outcome.Error);
    }
}

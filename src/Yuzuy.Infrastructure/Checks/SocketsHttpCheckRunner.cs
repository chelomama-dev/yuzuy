using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Yuzuy.Application.Checks;

namespace Yuzuy.Infrastructure.Checks;

/// <summary>
/// Runs one check over a fresh connection. DNS resolution, the SSRF decision, the TCP connect, and the TLS
/// handshake all happen inside <see cref="SocketsHttpHandler.ConnectCallback"/>, so the validated address is exactly
/// the one connected to (no DNS rebinding window), and every redirect to a new host goes through the same guard.
/// </summary>
public sealed class SocketsHttpCheckRunner(ICheckAddressPolicy addressPolicy) : ICheckRunner
{
    public const int MaxBodyBytes = 512 * 1024;
    private const int MaxRedirects = 5;

    public async Task<CheckOutcome> RunAsync(CheckRequest request, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(request.TimeoutMs);

        var probe = new Probe(addressPolicy, timeout.Token);
        using var handler = CreateHandler(probe);
        using var client = new HttpMessageInvoker(handler, disposeHandler: false);

        try
        {
            return await SendAsync(client, request, probe, timeout.Token);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            if (timeout.IsCancellationRequested)
            {
                return probe.Fail($"The check timed out after {request.TimeoutMs} ms.");
            }

            return ex switch
            {
                _ when Find<BlockedTargetException>(ex) is not null => probe.Fail(
                    "Blocked: the target resolves to a private, loopback, or reserved address.") with { IsBlocked = true },
                _ when Find<HostNotFoundException>(ex) is not null => probe.Fail("The host name could not be resolved."),
                _ when Find<AuthenticationException>(ex) is not null => probe.Fail(probe.DescribeTlsFailure()),
                _ when Find<TooManyRedirectsException>(ex) is not null => probe.Fail($"Too many redirects (more than {MaxRedirects})."),
                _ when Find<SocketException>(ex) is { } socket => probe.Fail($"The connection failed ({socket.SocketErrorCode})."),
                HttpRequestException or IOException => probe.Fail(
                    "The server sent an invalid HTTP response or closed the connection."),
                // Never surface the exception text: it may quote request headers.
                _ => probe.Fail("The check could not be completed.")
            };
        }
    }

    private static SocketsHttpHandler CreateHandler(Probe probe) => new()
    {
        // A proxy (environment variables included) would resolve and connect on our behalf, bypassing the guard.
        UseProxy = false,
        UseCookies = false,
        // Redirects are followed by hand, so secret headers never reach another origin.
        AllowAutoRedirect = false,
        // Don't leak our trace context to monitored sites. It also keeps their URLs out of our telemetry: without a
        // propagator, .NET creates no activity for the request.
        ActivityHeadersPropagator = null,
        ConnectCallback = probe.ConnectAsync
    };

    private static async Task<CheckOutcome> SendAsync(
        HttpMessageInvoker client,
        CheckRequest request,
        Probe probe,
        CancellationToken ct)
    {
        var uri = new Uri(request.Url);
        var method = new HttpMethod(request.HttpMethod);
        var headers = request.Headers;
        var body = request.Body;

        for (var redirects = 0; ; redirects++)
        {
            using var message = CreateMessage(uri, method, headers, body);
            using var response = await probe.TimeToFirstByteAsync(() => client.SendAsync(message, ct));
            probe.HttpStatusCode = (int)response.StatusCode;

            if (!TryGetRedirect(uri, response, out var next)
                || !TryPrepareRedirect(uri, next, response.StatusCode, ref method, ref headers, ref body))
            {
                return await ReadOutcomeAsync(response, probe, ct);
            }

            if (redirects == MaxRedirects)
            {
                throw new TooManyRedirectsException();
            }

            probe.HttpStatusCode = null;
            uri = next;
        }
    }

    private static HttpRequestMessage CreateMessage(
        Uri uri,
        HttpMethod method,
        IReadOnlyDictionary<string, string> headers,
        string? body)
    {
        var message = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            message.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        }

        foreach (var (name, value) in headers)
        {
            if (!message.Headers.TryAddWithoutValidation(name, value))
            {
                message.Content?.Headers.TryAddWithoutValidation(name, value);
            }
        }

        if (message.Content is { Headers.ContentType: null } content && !content.Headers.Contains("Content-Type"))
        {
            var looksLikeJson = body!.AsSpan().TrimStart() is ['{' or '[', ..];
            content.Headers.TryAddWithoutValidation(
                "Content-Type",
                looksLikeJson ? "application/json; charset=utf-8" : "text/plain; charset=utf-8");
        }

        if (!message.Headers.Contains("User-Agent"))
        {
            message.Headers.TryAddWithoutValidation("User-Agent", "Yuzuy-Monitor/1.0 (+https://getyuzuy.com)");
        }

        return message;
    }

    private static bool TryGetRedirect(Uri current, HttpResponseMessage response, out Uri next)
    {
        next = current;
        if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)
            || response.Headers.Location is not { } location)
        {
            return false;
        }

        next = location.IsAbsoluteUri ? location : new Uri(current, location);
        var isDowngrade = current.Scheme == Uri.UriSchemeHttps && next.Scheme == Uri.UriSchemeHttp;
        return next.Scheme is "http" or "https" && !isDowngrade;
    }

    /// <summary>Adjusts the next request; false when following would send the body to another origin.</summary>
    private static bool TryPrepareRedirect(
        Uri current,
        Uri next,
        HttpStatusCode status,
        ref HttpMethod method,
        ref IReadOnlyDictionary<string, string> headers,
        ref string? body)
    {
        var keepsMethod = status is HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
        var isCrossOrigin = Uri.Compare(
            current, next, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0;

        if (keepsMethod && isCrossOrigin && body is not null)
        {
            return false;
        }

        if (!keepsMethod)
        {
            body = null;
            if (method != HttpMethod.Head)
            {
                method = HttpMethod.Get;
            }
        }

        if (isCrossOrigin)
        {
            headers = new Dictionary<string, string>();
        }

        return true;
    }

    private static async Task<CheckOutcome> ReadOutcomeAsync(HttpResponseMessage response, Probe probe, CancellationToken ct)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in response.Headers.NonValidated.Concat(response.Content.Headers.NonValidated))
        {
            headers[name] = string.Join(", ", values);
        }

        var body = await ReadBodyAsync(response, ct);

        return probe.Complete() with { ResponseHeaders = headers, ResponseBody = body };
    }

    private static async Task<string> ReadBodyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[16 * 1024];
        using var content = new MemoryStream();
        while (content.Length < MaxBodyBytes)
        {
            var wanted = (int)Math.Min(buffer.Length, MaxBodyBytes - content.Length);
            var read = await stream.ReadAsync(buffer.AsMemory(0, wanted), ct);
            if (read == 0)
            {
                break;
            }

            content.Write(buffer, 0, read);
        }

        content.Position = 0;
        using var reader = new StreamReader(content, GetEncoding(response), detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct);
    }

    private static Encoding GetEncoding(HttpResponseMessage response)
    {
        try
        {
            return response.Content.Headers.ContentType?.CharSet is { Length: > 0 } charset
                ? Encoding.GetEncoding(charset.Trim('"'))
                : Encoding.UTF8;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.UTF8;
        }
    }

    private static T? Find<T>(Exception? ex) where T : Exception
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is T match)
            {
                return match;
            }
        }

        return null;
    }

    private sealed class BlockedTargetException : Exception;

    private sealed class HostNotFoundException : Exception;

    private sealed class TooManyRedirectsException : Exception;

    /// <summary>State of one run: opens guarded connections and adds up what each phase took, redirects included.</summary>
    private sealed class Probe(ICheckAddressPolicy addressPolicy, CancellationToken runToken)
    {
        private readonly long _started = Stopwatch.GetTimestamp();
        private TimeSpan? _dns;
        private TimeSpan? _tcp;
        private TimeSpan? _tls;
        private TimeSpan? _ttfb;
        private DateTimeOffset? _sslExpiresAtUtc;
        private string? _sslIssuer;
        private SslPolicyErrors _sslErrors;
        private readonly List<IPAddress> _addresses = [];

        public int? HttpStatusCode { get; set; }

        private TimeSpan ConnectTime =>
            (_dns ?? TimeSpan.Zero) + (_tcp ?? TimeSpan.Zero) + (_tls ?? TimeSpan.Zero);

        public CheckOutcome Complete() => new()
        {
            HttpStatusCode = HttpStatusCode,
            DnsMs = ToMs(_dns),
            TcpMs = ToMs(_tcp),
            TlsMs = ToMs(_tls),
            TtfbMs = ToMs(_ttfb),
            TotalMs = (int)Stopwatch.GetElapsedTime(_started).TotalMilliseconds,
            SslExpiresAtUtc = _sslExpiresAtUtc,
            SslIssuer = _sslIssuer,
            Addresses = _addresses
        };

        public CheckOutcome Fail(string error) => Complete() with { Error = error };

        public string DescribeTlsFailure() => _sslErrors == SslPolicyErrors.None
            ? "The TLS handshake failed."
            : $"The TLS certificate is not valid ({_sslErrors}).";

        public async Task<HttpResponseMessage> TimeToFirstByteAsync(Func<Task<HttpResponseMessage>> send)
        {
            var started = Stopwatch.GetTimestamp();
            var connectTimeBefore = ConnectTime;
            var response = await send();
            var waiting = Stopwatch.GetElapsedTime(started) - (ConnectTime - connectTimeBefore);
            _ttfb = (_ttfb ?? TimeSpan.Zero) + (waiting > TimeSpan.Zero ? waiting : TimeSpan.Zero);
            return response;
        }

        public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
        {
            // The handler may let a connect outlive its request; the check's own timeout must still end it.
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, runToken);
            var endPoint = context.DnsEndPoint;
            var addresses = await ResolveAsync(endPoint.Host, linked.Token);

            _addresses.AddRange(addresses);

            if (!addresses.All(addressPolicy.IsAllowed))
            {
                throw new BlockedTargetException();
            }

            var stream = await ConnectTcpAsync(addresses, endPoint.Port, linked.Token);
            if (context.InitialRequestMessage.RequestUri!.Scheme != Uri.UriSchemeHttps)
            {
                return stream;
            }

            return await AuthenticateAsync(stream, endPoint.Host, linked.Token);
        }

        private async Task<IPAddress[]> ResolveAsync(string host, CancellationToken ct)
        {
            if (IPAddress.TryParse(host, out var literal))
            {
                return [literal];
            }

            var started = Stopwatch.GetTimestamp();
            try
            {
                var addresses = await Dns.GetHostAddressesAsync(host, ct);
                if (addresses.Length == 0)
                {
                    throw new HostNotFoundException();
                }

                // IPv4 first: addresses are tried in order, and a broken IPv6 route would eat the whole timeout.
                return [.. addresses.OrderBy(a => a.AddressFamily == AddressFamily.InterNetworkV6)];
            }
            catch (SocketException)
            {
                throw new HostNotFoundException();
            }
            finally
            {
                _dns = (_dns ?? TimeSpan.Zero) + Stopwatch.GetElapsedTime(started);
            }
        }

        private async Task<NetworkStream> ConnectTcpAsync(IPAddress[] addresses, int port, CancellationToken ct)
        {
            var started = Stopwatch.GetTimestamp();
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(addresses, port, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
            finally
            {
                _tcp = (_tcp ?? TimeSpan.Zero) + Stopwatch.GetElapsedTime(started);
            }
        }

        private async Task<SslStream> AuthenticateAsync(Stream inner, string host, CancellationToken ct)
        {
            var started = Stopwatch.GetTimestamp();
            var ssl = new SslStream(inner);
            try
            {
                await ssl.AuthenticateAsClientAsync(
                    new SslClientAuthenticationOptions
                    {
                        TargetHost = host,
                        ApplicationProtocols = [SslApplicationProtocol.Http11],
                        RemoteCertificateValidationCallback = InspectCertificate,
                        CertificateChainPolicy = new X509ChainPolicy
                        {
                            RevocationMode = X509RevocationMode.NoCheck,
                            // Certificates can name URLs to download issuers from: an SSRF vector outside our socket.
                            DisableCertificateDownloads = true
                        }
                    },
                    ct);
                return ssl;
            }
            catch
            {
                await ssl.DisposeAsync();
                throw;
            }
            finally
            {
                _tls = (_tls ?? TimeSpan.Zero) + Stopwatch.GetElapsedTime(started);
            }
        }

        private bool InspectCertificate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
        {
            _sslErrors = errors;
            if (certificate is X509Certificate2 certificate2)
            {
                // Captured even when invalid: an expired certificate is exactly what users need to see.
                _sslExpiresAtUtc = new DateTimeOffset(certificate2.NotAfter.ToUniversalTime());
                _sslIssuer = certificate2.Issuer.Length <= 512 ? certificate2.Issuer : certificate2.Issuer[..512];
            }

            return errors == SslPolicyErrors.None;
        }

        private static int? ToMs(TimeSpan? elapsed) => elapsed is { } e ? (int)e.TotalMilliseconds : null;
    }
}

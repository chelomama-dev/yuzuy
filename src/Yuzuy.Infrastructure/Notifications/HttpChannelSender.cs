using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Yuzuy.Application.Alerts.Channels;
using Yuzuy.Domain.Notifications;
using Yuzuy.Infrastructure.Checks;

namespace Yuzuy.Infrastructure.Notifications;

/// <summary>
/// Posts to channel URLs. Users choose them, so they get the same SSRF guard as checks: the address that was validated
/// is the one connected to, and redirects aren't followed.
/// </summary>
public sealed class HttpChannelSender(ICheckAddressPolicy addressPolicy, TimeProvider clock) : IChannelSender, IDisposable
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromHours(1);

    private readonly HttpMessageInvoker _http = new(new SocketsHttpHandler
    {
        // A proxy would resolve and connect on our behalf, bypassing the guard.
        UseProxy = false,
        UseCookies = false,
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        // Without a propagator .NET creates no activity, so these URLs, which are credentials, stay out of telemetry.
        ActivityHeadersPropagator = null,
        SslOptions = new SslClientAuthenticationOptions
        {
            CertificateChainPolicy = new X509ChainPolicy
            {
                RevocationMode = X509RevocationMode.NoCheck,
                // Certificates can name URLs to download issuers from: an SSRF vector outside our socket.
                DisableCertificateDownloads = true
            }
        },
        ConnectCallback = (context, ct) => ConnectAsync(addressPolicy, context.DnsEndPoint, ct)
    });

    public async Task<ChannelSendResult> SendAsync(ChannelRequest request, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);

        using var message = new HttpRequestMessage(HttpMethod.Post, request.Url)
        {
            Content = new StringContent(request.JsonBody, Encoding.UTF8, "application/json")
        };
        message.Headers.TryAddWithoutValidation("User-Agent", "Yuzuy-Webhook/1.0 (+https://getyuzuy.com)");
        foreach (var (name, value) in request.Headers)
        {
            message.Headers.TryAddWithoutValidation(name, value);
        }

        try
        {
            // The invoker returns after the headers; the body is never read.
            using var response = await _http.SendAsync(message, timeout.Token);
            return Classify(request.Kind, response);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return new ChannelSendResult(ChannelSendStatus.Failed, Describe(ex, timeout.IsCancellationRequested));
        }
    }

    private ChannelSendResult Classify(AlertChannelKind kind, HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return ChannelSendResult.Sent;
        }

        var error = string.Create(CultureInfo.InvariantCulture, $"HTTP {(int)response.StatusCode}");
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return new ChannelSendResult(ChannelSendStatus.RateLimited, error, RetryAfter(response));
        }

        // How each one says the webhook was deleted. A 404 from someone's own server may just be a deploy, and a 403
        // from Discord may be its firewall, not the webhook.
        var gone = kind switch
        {
            AlertChannelKind.Discord => response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound,
            AlertChannelKind.Slack => response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Gone,
            _ => response.StatusCode == HttpStatusCode.Gone
        };
        return new ChannelSendResult(gone ? ChannelSendStatus.Gone : ChannelSendStatus.Failed, error);
    }

    private TimeSpan RetryAfter(HttpResponseMessage response)
    {
        var wait = response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - clock.GetUtcNow(),
            _ => TimeSpan.FromMinutes(1)
        };
        return wait < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : wait > MaxRetryAfter ? MaxRetryAfter : wait;
    }

    /// <summary>Fixed codes: an exception's text could quote the URL.</summary>
    private static string Describe(Exception exception, bool timedOut)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is BlockedAddressException)
            {
                return ChannelErrors.BlockedAddress;
            }

            if (ex is AuthenticationException)
            {
                return ChannelErrors.Tls;
            }
        }

        return timedOut ? ChannelErrors.Timeout : ChannelErrors.Connection;
    }

    private static async ValueTask<Stream> ConnectAsync(ICheckAddressPolicy policy, DnsEndPoint endPoint, CancellationToken ct)
    {
        var addresses = IPAddress.TryParse(endPoint.Host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(endPoint.Host, ct);
        if (!addresses.All(policy.IsAllowed))
        {
            throw new BlockedAddressException();
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // IPv4 first: addresses are tried in order, and a broken IPv6 route would eat the whole timeout.
            await socket.ConnectAsync(
                [.. addresses.OrderBy(a => a.AddressFamily == AddressFamily.InterNetworkV6)], endPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public void Dispose() => _http.Dispose();

    private sealed class BlockedAddressException : Exception;
}

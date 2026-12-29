using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;

namespace Yuzuy.Api.Tests;

/// <summary>Runs the API against a local stand-in for the Application Insights endpoint and reads what it receives.</summary>
public sealed class TelemetryTests
{
    private const string PingToken = "secretPingToken1234567";

    static TelemetryTests() =>
        // The exporter's own usage statistics would go to Microsoft from every test run.
        Environment.SetEnvironmentVariable("APPLICATIONINSIGHTS_STATSBEAT_DISABLED", "true");

    [Fact]
    public async Task ApplicationInsights_ReceivesRequestsAndWarnings_WithoutTokensOrProbes()
    {
        var received = new ConcurrentQueue<string>();
        await using var ingestion = await StartIngestionAsync(received);

        await using (var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting(
                "APPLICATIONINSIGHTS_CONNECTION_STRING",
                $"InstrumentationKey={Guid.NewGuid()};IngestionEndpoint={ingestion.Url}/")
            // High enough that no request is sampled out.
            .UseSetting("ApplicationInsights:TracesPerSecond", "100000")))
        {
            using var client = factory.CreateClient();
            // The probes go first: once the request below has arrived, they would have arrived too.
            await client.GetAsync("/alive");
            await client.GetAsync("/health");
            // No database here, so the ping ends in an error log, which carries the request's path as a scope.
            await client.PostAsync($"/hb/{PingToken}", content: null);
            var response = await client.PostAsync("/api/email/unsubscribe?token=secret-token", content: null);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var logger = factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TelemetryTests");
            logger.LogWarning("a-warning");
            logger.LogInformation("an-information");

            Assert.True(factory.Services.GetRequiredService<LoggerProvider>().ForceFlush(10_000));
            // The request's activity ends just after the client gets the response, so the first flush may miss it.
            var tracer = factory.Services.GetRequiredService<TracerProvider>();
            for (var attempt = 0; attempt < 100 && !received.Any(IsRequest); attempt++)
            {
                Assert.True(tracer.ForceFlush(10_000));
                await Task.Delay(50);
            }
        }

        var telemetry = string.Join('\n', received);
        Assert.Contains("/api/email/unsubscribe", telemetry);
        Assert.Contains("a-warning", telemetry);
        Assert.DoesNotContain("secret-token", telemetry);
        Assert.Contains("/hb/redacted", telemetry);
        Assert.DoesNotContain(PingToken, telemetry);
        Assert.DoesNotContain("an-information", telemetry);
        Assert.DoesNotContain("/alive", telemetry);
        Assert.DoesNotContain("/health", telemetry);
    }

    private static bool IsRequest(string payload) =>
        payload.Contains("/api/email/unsubscribe", StringComparison.Ordinal);

    private static async Task<Ingestion> StartIngestionAsync(ConcurrentQueue<string> received)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.Run(async context =>
        {
            Stream body = context.Request.Headers.ContentEncoding == "gzip"
                ? new GZipStream(context.Request.Body, CompressionMode.Decompress)
                : context.Request.Body;
            using var reader = new StreamReader(body, Encoding.UTF8);
            var payload = await reader.ReadToEndAsync();
            received.Enqueue(payload);
            var items = payload.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
            await context.Response.WriteAsJsonAsync(new { itemsReceived = items, itemsAccepted = items, errors = Array.Empty<object>() });
        });
        await app.StartAsync();
        var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new Ingestion(app, url);
    }

    private sealed record Ingestion(WebApplication App, string Url) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }
}

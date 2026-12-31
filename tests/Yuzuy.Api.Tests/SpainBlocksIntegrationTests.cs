using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Domain.Monitors;
using Yuzuy.Infrastructure.Checks;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class SpainBlocksIntegrationTests(YuzuyApiFixture fixture) : IAsyncLifetime
{
    private static readonly IPAddress Shared = IPAddress.Parse("188.114.96.5");

    private readonly FakeCheckRunner _runner = new()
    {
        Next = new CheckOutcome { HttpStatusCode = 200, TotalMs = 1, Addresses = [Shared] }
    };
    private readonly RecordingPush _push = new();
    private readonly MovingClock _clock = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string _teamId = null!;

    public async Task InitializeAsync()
    {
        _factory = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<ICheckRunner>(_runner);
            s.AddSingleton<IPushNotificationSender>(_push);
            s.AddSingleton<TimeProvider>(_clock);
        }));
        _client = NewUser("madrid");
        _teamId = await _client.CreateTeamAsync();
        await SetUpUserAsync(_client, "Europe/Madrid", "madrid-token");
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Block_IsShown_AndGoesAway_WithoutTouchingTheStatus()
    {
        var monitor = await CreateAsync("Shop");
        Assert.Equal(JsonValueKind.Null, (await BlockedByAsync(monitor)).ValueKind);

        SetBlocked("188.114.96.5");
        await RunAsync(monitor);

        Assert.Equal(["Movistar"], Names(await BlockedByAsync(monitor)));
        var listed = Assert.Single((await _client.GetAsync($"/api/teams/{_teamId}/monitors", HttpStatusCode.OK))
            .GetProperty("monitors").EnumerateArray());
        Assert.Equal(["Movistar"], Names(listed.GetProperty("blockedInSpainBy")));
        Assert.Equal("up", listed.Id("status"));
        Assert.Empty((await _client.GetAsync($"/api/teams/{_teamId}/incidents", HttpStatusCode.OK))
            .GetProperty("incidents").EnumerateArray());

        SetBlocked("");
        await RunAsync(monitor);
        Assert.Empty(Names(await BlockedByAsync(monitor)));

        // Hours later nobody has looked again, so it is unknown.
        _clock.Now += TimeSpan.FromHours(3);
        Assert.Equal(JsonValueKind.Null, (await BlockedByAsync(monitor)).ValueKind);
    }

    [Fact]
    public async Task Alert_IsOnePerTeamAndMatchDay_AndOnlyForMembersInSpain()
    {
        using var abroad = NewUser("london");
        await SetUpUserAsync(abroad, "Europe/London", "london-token");
        await JoinAsync(abroad);
        var first = await CreateAsync("Shop");
        var second = await CreateAsync("Blog");

        SetBlocked("188.114.96.5");
        await RunAsync(first);
        await RunAsync(second);
        SetBlocked("");
        await RunAsync(first);
        SetBlocked("188.114.96.5");
        await RunAsync(first);

        var (token, message) = Assert.Single(_push.Sent);
        Assert.Equal("madrid-token", token);
        Assert.Equal("blocked_in_spain", message.Data["type"]);
        Assert.Equal(first.MonitorId.ToString(), message.Data["monitorId"]);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
            Assert.False(await db.EmailOutbox.AnyAsync(e => e.TeamId == first.TeamId));
        }

        // The block that is still there the next day is not news; one that comes back is.
        _clock.Now += TimeSpan.FromHours(13);
        SetBlocked("188.114.96.5");
        await RunAsync(first);
        Assert.Single(_push.Sent);
        SetBlocked("");
        await RunAsync(first);
        SetBlocked("188.114.96.5");
        await RunAsync(first);
        Assert.Equal(2, _push.Sent.Count);
    }

    [Fact]
    public async Task MonitorThatIsDown_GetsItsIncident_NotABlockAlert()
    {
        var monitor = await CreateAsync("Shop");
        _runner.Next = new CheckOutcome { HttpStatusCode = 500, TotalMs = 1, Addresses = [Shared] };
        SetBlocked("188.114.96.5");

        await RunAsync(monitor);

        Assert.Equal("incident_opened", Assert.Single(_push.Sent).Message.Data["type"]);
    }

    [Fact]
    public async Task CheckNow_InTheApi_KeepsWhatTheWorkerSaw()
    {
        var monitor = await CreateAsync("Shop");
        SetBlocked("188.114.96.5");
        await RunAsync(monitor);

        // Another API instance, whose block list nobody refreshes.
        await using var api = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<ICheckRunner>(_runner);
            s.AddSingleton<TimeProvider>(_clock);
        }));
        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CheckExecutor>().CheckNowAsync(monitor, CancellationToken.None);

        Assert.Equal(["Movistar"], Names(await BlockedByAsync(monitor)));
    }

    [Fact]
    public async Task MissedPing_WhileOurApiWasBlocked_SaysSo()
    {
        var created = await _client.PostAsync(
            $"/api/teams/{_teamId}/heartbeats",
            new { name = "Backup", periodSeconds = 3600, graceSeconds = 300 },
            HttpStatusCode.Created);
        var heartbeat = new MonitorRef(Guid.Parse(_teamId), Guid.Parse(created.Id("monitorId")!));
        using var job = _factory.CreateClient();
        using var ping = await job.PostAsync(created.Id("pingPath"), null);
        Assert.Equal(HttpStatusCode.NoContent, ping.StatusCode);

        _clock.Now += TimeSpan.FromSeconds(3600);
        SetBlocked("188.114.96.5", ownApi: Shared);
        _clock.Now += TimeSpan.FromSeconds(301);
        await RunAsync(heartbeat);

        var incident = Assert.Single((await _client.GetAsync($"/api/teams/{_teamId}/incidents", HttpStatusCode.OK))
            .GetProperty("incidents").EnumerateArray());
        Assert.Contains("Movistar blocked Yuzuy's address in Spain", incident.Id("errorSummary"));
    }

    private void SetBlocked(string movistar, IPAddress? ownApi = null) =>
        _factory.Services.GetRequiredService<SpainBlockList>().Replace(
            [SpainBlockFeed.Parse("Movistar", movistar), SpainBlockFeed.Parse("DIGI", "")],
            ownApi is null ? [] : [ownApi]);

    private async Task RunAsync(MonitorRef monitor)
    {
        using var scope = _factory.Services.CreateScope();
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<CheckExecutor>()
            .RunScheduledAsync(monitor, CancellationToken.None));
    }

    private async Task<MonitorRef> CreateAsync(string name)
    {
        var created = await _client.CreateMonitorAsync(_teamId, ApiTestExtensions.MonitorBody(name, "https://shop.example.com/"));
        return new MonitorRef(Guid.Parse(_teamId), Guid.Parse(created.Id("monitorId")!));
    }

    private async Task<JsonElement> BlockedByAsync(MonitorRef monitor) =>
        (await _client.GetAsync($"/api/teams/{_teamId}/monitors/{monitor.MonitorId}", HttpStatusCode.OK))
        .GetProperty("blockedInSpainBy");

    private static string[] Names(JsonElement array) => [.. array.EnumerateArray().Select(e => e.GetString()!)];

    private HttpClient NewUser(string name)
    {
        var id = $"{name}-{Guid.NewGuid():N}";
        return YuzuyApiFixture.CreateClientForUser(_factory, $"oid-{id}", $"{id}@getyuzuy.com", name);
    }

    private static async Task SetUpUserAsync(HttpClient client, string timeZone, string pushToken)
    {
        await client.GetAsync("/api/me", HttpStatusCode.OK);
        await client.PatchAsync("/api/me", new { timeZone }, HttpStatusCode.OK);
        var response = await client.PutAsJsonAsync($"/api/me/devices/{Guid.NewGuid()}", new { platform = "android", pushToken });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task JoinAsync(HttpClient other)
    {
        var email = (await other.GetAsync("/api/me", HttpStatusCode.OK)).Id("email");
        var invite = await _client.PostAsync($"/api/teams/{_teamId}/invitations", new { email }, HttpStatusCode.Created);
        await other.PostAsync($"/api/invitations/{invite.Id("invitationId")}/accept", null, HttpStatusCode.OK);
    }

    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class RecordingPush : IPushNotificationSender
    {
        private readonly ConcurrentQueue<(string Token, PushNotificationMessage Message)> _sent = new();

        public IReadOnlyCollection<(string Token, PushNotificationMessage Message)> Sent => _sent;

        public Task<PushSendStatus> SendAsync(string pushToken, string platform, PushNotificationMessage message, CancellationToken ct)
        {
            _sent.Enqueue((pushToken, message));
            return Task.FromResult(PushSendStatus.Sent);
        }
    }
}

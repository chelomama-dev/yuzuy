using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Alerts.Channels;
using Yuzuy.Application.Checks;
using Yuzuy.Domain.Notifications;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class AlertChannelIntegrationTests(YuzuyApiFixture fixture)
{
    private const string DiscordUrl = "https://discord.com/api/webhooks/123/top-secret";

    private static object Body(string kind = "discord", string url = DiscordUrl, string name = "Ops") =>
        new { kind, name, url, language = "es" };

    [Fact]
    public async Task Admins_CreateTestAndDelete_AndTheUrlNeverComesBack()
    {
        var sender = new FakeSender();
        await using var factory = FactoryWith(sender);
        using var client = NewUser(factory);
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/alert-channels";

        var discord = await client.PostAsync(url, Body(), HttpStatusCode.Created);
        Assert.DoesNotContain("top-secret", discord.GetRawText());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, discord.GetProperty("signingSecret").ValueKind);
        var webhook = await client.PostAsync(url, Body("webhook", "https://example.com/hook?key=top-secret"), HttpStatusCode.Created);
        Assert.StartsWith("whsec_", webhook.Id("signingSecret"));

        var list = await client.GetAsync(url, HttpStatusCode.OK);
        Assert.Equal(2, list.GetProperty("channels").GetArrayLength());
        Assert.DoesNotContain("top-secret", list.GetRawText());
        Assert.DoesNotContain("whsec_", list.GetRawText());
        Assert.Equal("example.com", list.GetProperty("channels")[1].Id("host"));

        using (var scope = factory.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<YuzuyDbContext>().AlertChannels
                .AsNoTracking().Where(c => c.TeamId == Guid.Parse(teamId)).ToListAsync();
            Assert.All(stored, c => Assert.DoesNotContain("top-secret", c.EncryptedUrl));
        }

        var channelId = discord.GetProperty("channel").Id("channelId");
        sender.Next = new ChannelSendResult(ChannelSendStatus.Gone, "HTTP 404");
        var failed = await client.PostAsync($"{url}/{channelId}/test", null, HttpStatusCode.OK);
        Assert.False(failed.GetProperty("delivered").GetBoolean());
        Assert.Equal("HTTP 404", failed.Id("error"));

        sender.Next = ChannelSendResult.Sent;
        Assert.True((await client.PostAsync($"{url}/{channelId}/test", null, HttpStatusCode.OK)).GetProperty("delivered").GetBoolean());
        Assert.Equal(DiscordUrl, sender.Sent[^1].Url.AbsoluteUri);

        await client.DeleteAsync($"{url}/{channelId}", HttpStatusCode.NoContent);
        await client.DeleteAsync($"{url}/{channelId}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OnlyAdminsChangeChannels_AndOtherTeamsSeeNothing()
    {
        using var owner = fixture.CreateClientForNewUser();
        var suffix = Guid.NewGuid().ToString("N");
        using var member = fixture.CreateClientForUser($"oid-{suffix}", $"{suffix}@getyuzuy.com", "Grace");
        using var stranger = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/alert-channels";
        var channelId = (await owner.PostAsync(url, Body(), HttpStatusCode.Created)).GetProperty("channel").Id("channelId");
        await member.GetAsync("/api/me", HttpStatusCode.OK);
        var invite = await owner.PostAsync(
            $"/api/teams/{teamId}/invitations", new { email = $"{suffix}@getyuzuy.com" }, HttpStatusCode.Created);
        await member.PostAsync($"/api/invitations/{invite.Id("invitationId")}/accept", null, HttpStatusCode.OK);

        await member.GetAsync(url, HttpStatusCode.OK);
        await member.PostAsync(url, Body(), HttpStatusCode.Forbidden);
        await member.PostAsync($"{url}/{channelId}/test", null, HttpStatusCode.Forbidden);
        await member.DeleteAsync($"{url}/{channelId}", HttpStatusCode.Forbidden);

        await stranger.GetAsync(url, HttpStatusCode.NotFound);
        await stranger.PostAsync(url, Body(), HttpStatusCode.NotFound);
        await stranger.DeleteAsync($"{url}/{channelId}", HttpStatusCode.NotFound);

        // An admin of another team can't reach it through their own.
        var otherTeam = await stranger.CreateTeamAsync();
        await stranger.PostAsync($"/api/teams/{otherTeam}/alert-channels/{channelId}/test", null, HttpStatusCode.NotFound);
        await stranger.DeleteAsync($"/api/teams/{otherTeam}/alert-channels/{channelId}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AccessTokens_CantTouchChannels()
    {
        using var owner = fixture.CreateClientForNewUser();
        var teamId = await owner.CreateTeamAsync();
        var token = (await owner.PostAsync(
            $"/api/teams/{teamId}/access-tokens", new { name = "CI", scope = "write", expiresInDays = 30 }, HttpStatusCode.Created)).Id("token");
        using var cli = fixture.CreateAnonymousClient();
        cli.DefaultRequestHeaders.Authorization = new("Bearer", token);

        await cli.GetAsync($"/api/teams/{teamId}/monitors", HttpStatusCode.OK);
        Assert.False((await cli.GetAsync($"/api/teams/{teamId}/alert-channels")).IsSuccessStatusCode);
        Assert.False((await cli.PostAsync($"/api/teams/{teamId}/alert-channels", null)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Limits_AndValidation()
    {
        var sender = new FakeSender();
        await using var factory = FactoryWith(sender);
        using var client = NewUser(factory);
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/alert-channels";

        var invalid = await client.PostAsync(
            url, new { kind = "slack", name = " ", url = DiscordUrl, language = "fr" }, HttpStatusCode.BadRequest);
        Assert.Equal(["language", "name", "url"], invalid.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());
        await client.PostAsync(url, Body(kind: "telegram"), HttpStatusCode.BadRequest);

        var channelId = "";
        for (var i = 0; i < 5; i++)
        {
            channelId = (await client.PostAsync(url, Body(), HttpStatusCode.Created)).GetProperty("channel").Id("channelId");
        }

        await client.PostAsync(url, Body(), HttpStatusCode.Conflict);

        for (var i = 0; i < 20; i++)
        {
            await client.PostAsync($"{url}/{channelId}/test", null, HttpStatusCode.OK);
        }

        await client.PostAsync($"{url}/{channelId}/test", null, HttpStatusCode.TooManyRequests);
        Assert.Equal(20, sender.Sent.Count);
    }

    [Fact]
    public async Task Incident_GoesToTheTeamsChannels_AndADeletedWebhookTurnsItsChannelOff()
    {
        var sender = new FakeSender();
        var runner = new FakeCheckRunner();
        await using var factory = FactoryWith(sender, runner);
        using var client = NewUser(factory);
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/alert-channels";
        await client.PostAsync(url, Body(), HttpStatusCode.Created);
        var monitorId = (await client.CreateMonitorAsync(
            teamId, ApiTestExtensions.MonitorBody("Pagos", "https://pagos.example.com/health?apiKey=hidden"))).Id("monitorId");

        runner.Next = new CheckOutcome { HttpStatusCode = 500, TotalMs = 20 };
        await client.PostAsync($"/api/teams/{teamId}/monitors/{monitorId}/check-now", null, HttpStatusCode.OK);
        await DrainAsync(factory);

        var alert = Assert.Single(sender.Sent);
        Assert.Contains("Pagos", alert.JsonBody);
        Assert.Contains("Monitor caído", alert.JsonBody);
        Assert.DoesNotContain("pagos.example.com", alert.JsonBody);

        sender.Next = new ChannelSendResult(ChannelSendStatus.Gone, "HTTP 404");
        runner.Next = new CheckOutcome { HttpStatusCode = 200, TotalMs = 20 };
        for (var i = 0; i < 2; i++)
        {
            await client.PostAsync($"/api/teams/{teamId}/monitors/{monitorId}/check-now", null, HttpStatusCode.OK);
        }

        await DrainAsync(factory);
        var channel = (await client.GetAsync(url, HttpStatusCode.OK)).GetProperty("channels")[0];
        Assert.True(channel.GetProperty("isDisabled").GetBoolean());
        Assert.Equal("HTTP 404", channel.Id("lastError"));

        // A test that works turns it back on.
        sender.Next = ChannelSendResult.Sent;
        await client.PostAsync($"{url}/{channel.Id("channelId")}/test", null, HttpStatusCode.OK);
        channel = (await client.GetAsync(url, HttpStatusCode.OK)).GetProperty("channels")[0];
        Assert.False(channel.GetProperty("isDisabled").GetBoolean());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, channel.GetProperty("lastError").ValueKind);
    }

    [Fact]
    public async Task Outbox_KeepsTheOrderOfAChannel_WhileItsFirstAlertIsRetried()
    {
        using var client = fixture.CreateClientForNewUser();
        var teamId = await client.CreateTeamAsync();
        var channelId = Guid.Parse((await client.PostAsync(
            $"/api/teams/{teamId}/alert-channels", Body(), HttpStatusCode.Created)).GetProperty("channel").Id("channelId"));

        // Far in the past, so these claims never see rows other tests queue in the shared database.
        var t0 = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var down = Row(channelId, t0, "incident_opened");
        var resolved = Row(channelId, t0.AddSeconds(30), "incident_resolved");
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        db.ChannelOutbox.Add(down);
        await db.SaveChangesAsync();
        var outbox = new ChannelOutbox(db);
        var ct = CancellationToken.None;

        var lease = t0.AddMinutes(5);
        Assert.Equal(down.Id, Assert.Single(await outbox.ClaimDueAsync(10, t0, lease, ct)).Message.Id);
        db.ChannelOutbox.Add(resolved);
        await db.SaveChangesAsync();
        Assert.Empty(await outbox.ClaimDueAsync(10, t0.AddMinutes(1), t0.AddMinutes(6), ct));

        await outbox.RetryLaterAsync(down.Id, 1, t0.AddMinutes(3), lease, ct);
        Assert.Empty(await outbox.ClaimDueAsync(10, t0.AddMinutes(2), t0.AddMinutes(7), ct));

        var both = await outbox.ClaimDueAsync(10, t0.AddMinutes(3), t0.AddMinutes(8), ct);
        Assert.Equal([down.Id, resolved.Id], both.Select(c => c.Message.Id));

        // Deleting the channel takes its queue along.
        await client.DeleteAsync($"/api/teams/{teamId}/alert-channels/{channelId}", HttpStatusCode.NoContent);
        Assert.False(await db.ChannelOutbox.AnyAsync(m => m.ChannelId == channelId));
    }

    [Fact]
    public async Task Processor_SpacesOutABurst_AndAFailureHoldsBackTheRest()
    {
        var sender = new FakeSender();
        await using var factory = FactoryWith(sender);
        using var client = NewUser(factory);
        var teamId = await client.CreateTeamAsync();
        var channelId = Guid.Parse((await client.PostAsync(
            $"/api/teams/{teamId}/alert-channels", Body(), HttpStatusCode.Created)).GetProperty("channel").Id("channelId"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        var start = DateTimeOffset.UtcNow.AddMinutes(-1);
        db.ChannelOutbox.AddRange(Enumerable.Range(0, 7).Select(i => Row(channelId, start.AddSeconds(i), "incident_opened")));
        await db.SaveChangesAsync();

        await DrainAsync(factory);
        Assert.Equal(ChannelOutboxProcessor.MaxPerChannel, sender.Sent.Count);
        var left = db.ChannelOutbox.AsNoTracking().Where(m => m.ChannelId == channelId).OrderBy(m => m.OccurredAtUtc);
        Assert.Equal(3, await left.CountAsync(m => m.LockedUntilUtc == null && m.NextAttemptAtUtc > start.AddMinutes(1)));

        await db.ChannelOutbox.Where(m => m.ChannelId == channelId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.NextAttemptAtUtc, start));
        sender.Next = new ChannelSendResult(ChannelSendStatus.Failed, "HTTP 500");
        await DrainAsync(factory);

        Assert.Equal(ChannelOutboxProcessor.MaxPerChannel + 1, sender.Sent.Count);
        Assert.Equal([1, 0, 0], (await left.ToListAsync()).Select(m => m.Attempts));
        Assert.Single((await left.ToListAsync()).Select(m => m.NextAttemptAtUtc).Distinct());
    }

    [Fact]
    public async Task RateLimitedChannels_KeepTheAlertAndShowIt()
    {
        var sender = new FakeSender { Next = new ChannelSendResult(ChannelSendStatus.RateLimited, "HTTP 429", TimeSpan.FromMinutes(5)) };
        await using var factory = FactoryWith(sender);
        using var client = NewUser(factory);
        var teamId = await client.CreateTeamAsync();
        var url = $"/api/teams/{teamId}/alert-channels";
        var channelId = Guid.Parse((await client.PostAsync(url, Body(), HttpStatusCode.Created)).GetProperty("channel").Id("channelId"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        db.ChannelOutbox.Add(Row(channelId, DateTimeOffset.UtcNow.AddSeconds(-1), "incident_opened"));
        await db.SaveChangesAsync();

        await DrainAsync(factory);

        var row = await db.ChannelOutbox.AsNoTracking().SingleAsync(m => m.ChannelId == channelId);
        Assert.Equal(0, row.Attempts);
        Assert.True(row.NextAttemptAtUtc > DateTimeOffset.UtcNow.AddMinutes(4));
        Assert.Equal("HTTP 429", (await client.GetAsync(url, HttpStatusCode.OK)).GetProperty("channels")[0].Id("lastError"));
    }

    private static ChannelOutboxMessage Row(Guid channelId, DateTimeOffset at, string type) => new()
    {
        ChannelId = channelId,
        MonitorId = Guid.NewGuid(),
        AlertType = type,
        MonitorName = "Pagos",
        OccurredAtUtc = at,
        NextAttemptAtUtc = at
    };

    private static async Task DrainAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ChannelOutboxProcessor>().ProcessBatchAsync(CancellationToken.None);
    }

    private WebApplicationFactory<Program> FactoryWith(IChannelSender sender, ICheckRunner? runner = null) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton(sender);
            s.AddSingleton(runner ?? new FakeCheckRunner());
        }));

    private static HttpClient NewUser(WebApplicationFactory<Program> factory)
    {
        var id = Guid.NewGuid().ToString("N");
        return YuzuyApiFixture.CreateClientForUser(factory, $"oid-{id}", $"{id}@getyuzuy.com", "Ada");
    }

    private sealed class FakeSender : IChannelSender
    {
        public List<ChannelRequest> Sent { get; } = [];

        public ChannelSendResult Next { get; set; } = ChannelSendResult.Sent;

        public Task<ChannelSendResult> SendAsync(ChannelRequest request, CancellationToken ct)
        {
            lock (Sent)
            {
                Sent.Add(request);
            }

            return Task.FromResult(Next);
        }
    }
}

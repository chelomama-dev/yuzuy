using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Checks;
using Yuzuy.Domain.Notifications;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class EmailAlertsIntegrationTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task EmailAlertsEnabled_IsOnByDefault_AndPatchable()
    {
        using var client = fixture.CreateClientForNewUser();

        var me = await client.GetAsync("/api/me", HttpStatusCode.OK);
        Assert.True(me.GetProperty("emailAlertsEnabled").GetBoolean());

        var off = await client.PatchAsync("/api/me", new { emailAlertsEnabled = false }, HttpStatusCode.OK);
        Assert.False(off.GetProperty("emailAlertsEnabled").GetBoolean());

        // Omitting it keeps the current value.
        var kept = await client.PatchAsync("/api/me", new { timeZone = "Europe/Madrid" }, HttpStatusCode.OK);
        Assert.False(kept.GetProperty("emailAlertsEnabled").GetBoolean());
    }

    [Fact]
    public async Task IncidentQueuesEmailsForMembersWhoWantThem_AndTheOneClickLinkTurnsThemOff()
    {
        var runner = new FakeCheckRunner();
        var sender = new RecordingEmailSender();
        await using var factory = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<ICheckRunner>(runner);
            s.AddSingleton<IEmailSender>(sender);
            s.AddSingleton<TimeProvider>(new NoWaitTimeProvider());
        }));

        var suffix = Guid.NewGuid().ToString("N");
        var ownerEmail = $"owner-{suffix}@getyuzuy.com";
        var memberEmail = $"member-{suffix}@getyuzuy.com";
        using var owner = YuzuyApiFixture.CreateClientForUser(factory, $"oid-owner-{suffix}", ownerEmail, "Ada");
        using var member = YuzuyApiFixture.CreateClientForUser(factory, $"oid-member-{suffix}", memberEmail, "Grace");

        var teamId = await owner.CreateTeamAsync();
        await member.GetAsync("/api/me", HttpStatusCode.OK);
        var invite = await owner.PostAsync($"/api/teams/{teamId}/invitations", new { email = memberEmail }, HttpStatusCode.Created);
        await member.PostAsync($"/api/invitations/{invite.Id("invitationId")}/accept", null, HttpStatusCode.OK);
        await member.PatchAsync("/api/me", new { emailAlertsEnabled = false }, HttpStatusCode.OK);
        // The language travels from the profile to the email (ADR 0010).
        await owner.PatchAsync("/api/me", new { language = "es" }, HttpStatusCode.OK);

        var monitorId = (await owner.CreateMonitorAsync(
            teamId,
            ApiTestExtensions.MonitorBody("Pagos", "https://pagos.example.com/health?apiKey=super-secret"))).Id("monitorId");

        runner.Next = new CheckOutcome { HttpStatusCode = 500, TotalMs = 20 };
        await owner.PostAsync($"/api/teams/{teamId}/monitors/{monitorId}/check-now", null, HttpStatusCode.OK);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
            var queued = await db.EmailOutbox.Where(e => e.TeamId == Guid.Parse(teamId)).ToListAsync();
            var row = Assert.Single(queued);
            Assert.Equal("incident_opened", row.AlertType);

            // Drain everything due (other tests may have queued rows too).
            var processor = scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>();
            while ((await processor.ProcessBatchAsync(CancellationToken.None)).Claimed > 0)
            {
            }

            Assert.False(await db.EmailOutbox.AnyAsync(e => e.TeamId == Guid.Parse(teamId)));
        }

        var email = Assert.Single(sender.Sent, e => e.To == ownerEmail);
        Assert.DoesNotContain(sender.Sent, e => e.To == memberEmail);
        Assert.Equal("Monitor caído: Pagos", email.Subject);
        Assert.DoesNotContain("pagos.example.com", email.PlainText);
        Assert.DoesNotContain("super-secret", email.Html);

        // Mail clients POST the one-click URL from the header with a form body and no credentials.
        var oneClick = email.Headers["List-Unsubscribe"].Trim('<', '>');
        using var anonymous = factory.CreateClient();
        var form = new FormUrlEncodedContent([new KeyValuePair<string, string>("List-Unsubscribe", "One-Click")]);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsync(oneClick, form)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsync(oneClick, null)).StatusCode);

        var me = await owner.GetAsync("/api/me", HttpStatusCode.OK);
        Assert.False(me.GetProperty("emailAlertsEnabled").GetBoolean());

        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsync("/api/email/unsubscribe?token=forged", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsync("/api/email/unsubscribe", null)).StatusCode);
    }

    [Fact]
    public async Task DeletingTheAccount_DropsItsPendingEmails()
    {
        var runner = new FakeCheckRunner { Next = new CheckOutcome { HttpStatusCode = 503, TotalMs = 5 } };
        await using var factory = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddSingleton<ICheckRunner>(runner)));

        var suffix = Guid.NewGuid().ToString("N");
        using var client = YuzuyApiFixture.CreateClientForUser(factory, $"oid-del-{suffix}", $"del-{suffix}@getyuzuy.com", "Del");
        var teamId = await client.CreateTeamAsync();
        var monitorId = (await client.CreateMonitorAsync(teamId)).Id("monitorId");
        await client.PostAsync($"/api/teams/{teamId}/monitors/{monitorId}/check-now", null, HttpStatusCode.OK);
        var userId = Guid.Parse((await client.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        Assert.True(await db.EmailOutbox.AnyAsync(e => e.UserId == userId));

        await client.DeleteAsync("/api/me", HttpStatusCode.NoContent);

        Assert.False(await db.EmailOutbox.AnyAsync(e => e.UserId == userId));
    }

    [Fact]
    public async Task Outbox_ClaimsAreExclusiveUntilTheLeaseEnds_AndOnlyTheHolderCanFinishARow()
    {
        using var client = fixture.CreateClientForNewUser();
        var userId = Guid.Parse((await client.GetAsync("/api/me", HttpStatusCode.OK)).Id("userId"));

        // Far in the past, so these claims never see (or lock) rows other tests queue in the shared database.
        var t0 = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var fresh = NewRow(userId, t0);
        var stale = NewRow(userId, t0.AddHours(-25));

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        db.EmailOutbox.AddRange(fresh, stale);
        await db.SaveChangesAsync();
        var outbox = new EmailOutbox(db);
        var ct = CancellationToken.None;

        var lease = t0.AddMinutes(5);
        var first = await outbox.ClaimDueAsync(10, t0, lease, ct);
        Assert.Equal(new[] { fresh.Id, stale.Id }.Order(), first.Select(e => e.Id).Order());
        Assert.All(first, e => Assert.True(e.ShouldSend is false, "The user is in no team, so nothing would be sent."));

        // While the lease runs, nobody else gets them.
        Assert.Empty(await outbox.ClaimDueAsync(10, t0.AddMinutes(4), t0.AddMinutes(9), ct));

        // After it ends, another replica takes them over with its own lease...
        var takeover = t0.AddMinutes(11);
        Assert.Equal(2, (await outbox.ClaimDueAsync(10, t0.AddMinutes(6), takeover, ct)).Count);

        // ...and the first replica can no longer remove or reschedule them.
        await outbox.RemoveAsync(fresh.Id, lease, ct);
        await outbox.RetryLaterAsync(fresh.Id, 3, t0.AddHours(1), lease, ct);
        var untouched = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == fresh.Id);
        Assert.Equal(0, untouched.Attempts);
        Assert.Equal(takeover, untouched.LockedUntilUtc);

        await outbox.RemoveAsync(fresh.Id, takeover, ct);
        Assert.False(await db.EmailOutbox.AnyAsync(e => e.Id == fresh.Id));

        // The 24 h cut-off.
        Assert.Equal(1, await outbox.RemoveCreatedBeforeAsync(t0.AddHours(-24), ct));
        Assert.False(await db.EmailOutbox.AnyAsync(e => e.Id == stale.Id));
    }

    private static EmailOutboxMessage NewRow(Guid userId, DateTimeOffset createdAt) => new()
    {
        UserId = userId,
        TeamId = Guid.NewGuid(),
        MonitorId = Guid.NewGuid(),
        AlertType = "incident_opened",
        MonitorName = "Pagos",
        OccurredAtUtc = createdAt,
        CreatedAtUtc = createdAt,
        NextAttemptAtUtc = createdAt
    };

    /// <summary>Real time, but delays finish at once so draining the outbox isn't paced at 2.4 s per email.</summary>
    private sealed class NoWaitTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            System.CreateTimer(callback, state, dueTime == Timeout.InfiniteTimeSpan ? dueTime : TimeSpan.Zero, period);
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<OutgoingEmail> Sent { get; } = [];

        public Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct)
        {
            lock (Sent)
            {
                Sent.Add(email);
            }

            return Task.FromResult(EmailSendResult.Sent);
        }
    }
}

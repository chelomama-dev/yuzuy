using System.Net;
using System.Net.Http.Json;
using Yuzuy.Application.Me;
using Yuzuy.Application.Teams;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class AuthAndTeamsIntegrationTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task GetMe_WithoutAuth_ReturnsUnauthorized()
    {
        using var client = fixture.CreateAnonymousClient();

        var response = await client.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MeAndDevices_LifecycleAndTransferBetweenUsers()
    {
        using var ada = fixture.CreateClientForUser("oid-ada-1", "ada@getyuzuy.com", "Ada Lovelace");
        using var grace = fixture.CreateClientForUser("oid-grace-1", "grace@getyuzuy.com", "Grace Hopper");

        // Initial GET /api/me creates user
        var me = await ada.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.NotNull(me);
        Assert.Equal("ada@getyuzuy.com", me.Email);
        Assert.Equal("Ada Lovelace", me.DisplayName);
        Assert.Equal("UTC", me.TimeZone);

        // PATCH /api/me updates time zone and quiet hours
        var patchResponse = await ada.PatchAsJsonAsync("/api/me", new
        {
            timeZone = "Europe/Madrid",
            quietHoursStart = "23:00",
            quietHoursEnd = "07:30"
        });
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);
        var updatedMe = await patchResponse.Content.ReadFromJsonAsync<MeResponse>();
        Assert.NotNull(updatedMe);
        Assert.Equal("Europe/Madrid", updatedMe.TimeZone);
        Assert.Equal("23:00", updatedMe.QuietHoursStart);
        Assert.Equal("07:30", updatedMe.QuietHoursEnd);

        // Invalid quiet hours (only start without end) returns 400
        var invalidPatch = await ada.PatchAsJsonAsync("/api/me", new
        {
            quietHoursStart = "22:00",
            quietHoursEnd = (string?)null
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPatch.StatusCode);

        // Register device for Ada, then transfer same installationId to Grace, then delete
        var installationId = Guid.NewGuid();
        var regAda = await ada.PutAsJsonAsync($"/api/me/devices/{installationId}", new
        {
            platform = "android",
            pushToken = "token-1"
        });
        Assert.Equal(HttpStatusCode.NoContent, regAda.StatusCode);

        var regGrace = await grace.PutAsJsonAsync($"/api/me/devices/{installationId}", new
        {
            platform = "android",
            pushToken = "token-2"
        });
        Assert.Equal(HttpStatusCode.NoContent, regGrace.StatusCode);

        var deleteGrace = await grace.DeleteAsync($"/api/me/devices/{installationId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteGrace.StatusCode);
    }

    [Fact]
    public async Task TeamsInvitationsAndCrossTeamIsolation()
    {
        using var admin = fixture.CreateClientForUser("oid-team-admin", "admin@getyuzuy.com", "Admin User");
        using var invitee = fixture.CreateClientForUser("oid-team-invitee", "invitee@getyuzuy.com", "Invitee User");
        using var outsider = fixture.CreateClientForUser("oid-team-outsider", "outsider@getyuzuy.com", "Outsider User");

        // Create team
        var createResp = await admin.PostAsJsonAsync("/api/teams", new { name = "Core API" });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var team = await createResp.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(team);
        Assert.Equal("Core API", team.Name);
        Assert.Single(team.Members);
        var adminUserId = team.Members[0].UserId;

        // Cross-team isolation: outsider MUST get 404 (never 403)
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/teams/{team.TeamId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PatchAsJsonAsync($"/api/teams/{team.TeamId}", new { name = "Hacked" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/teams/{team.TeamId}/invitations")).StatusCode);

        // Admin invites invitee
        var inviteResp = await admin.PostAsJsonAsync($"/api/teams/{team.TeamId}/invitations", new { email = "  INVITEE@getyuzuy.com " });
        Assert.Equal(HttpStatusCode.Created, inviteResp.StatusCode);
        var invitation = await inviteResp.Content.ReadFromJsonAsync<TeamInvitationDto>();
        Assert.NotNull(invitation);
        Assert.Equal("invitee@getyuzuy.com", invitation.Email);

        // Duplicate invitation returns 409 Conflict
        var dupInvite = await admin.PostAsJsonAsync($"/api/teams/{team.TeamId}/invitations", new { email = "invitee@getyuzuy.com" });
        Assert.Equal(HttpStatusCode.Conflict, dupInvite.StatusCode);

        // Invitee sees invitation in GET /api/me and accepts it
        var inviteeMe = await invitee.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.NotNull(inviteeMe);
        Assert.Contains(inviteeMe.Invitations, i => i.InvitationId == invitation.InvitationId);

        // Outsider cannot accept someone else's invitation (404)
        var outsiderAccept = await outsider.PostAsync($"/api/invitations/{invitation.InvitationId}/accept", null);
        Assert.Equal(HttpStatusCode.NotFound, outsiderAccept.StatusCode);

        var acceptResp = await invitee.PostAsync($"/api/invitations/{invitation.InvitationId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        var joinedTeam = await acceptResp.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(joinedTeam);
        Assert.Equal(2, joinedTeam.Members.Count);

        // Member gets 403 on admin-only rename
        var memberRename = await invitee.PatchAsJsonAsync($"/api/teams/{team.TeamId}", new { name = "Nope" });
        Assert.Equal(HttpStatusCode.Forbidden, memberRename.StatusCode);

        // Admin cannot demote themselves when they are the sole admin (409)
        var demoteSoleAdmin = await admin.PatchAsJsonAsync($"/api/teams/{team.TeamId}/members/{adminUserId}", new { role = "member" });
        Assert.Equal(HttpStatusCode.Conflict, demoteSoleAdmin.StatusCode);

        // Sole admin cannot leave while another member remains (409)
        var soleAdminLeave = await admin.DeleteAsync($"/api/teams/{team.TeamId}/members/{adminUserId}");
        Assert.Equal(HttpStatusCode.Conflict, soleAdminLeave.StatusCode);

        // Invitee leaves, then admin (last member) leaves -> team is deleted (404)
        var inviteeLeave = await invitee.DeleteAsync($"/api/teams/{team.TeamId}/members/{inviteeMe.UserId}");
        Assert.Equal(HttpStatusCode.NoContent, inviteeLeave.StatusCode);

        var lastMemberLeave = await admin.DeleteAsync($"/api/teams/{team.TeamId}/members/{adminUserId}");
        Assert.Equal(HttpStatusCode.NoContent, lastMemberLeave.StatusCode);

        var afterDelete = await admin.GetAsync($"/api/teams/{team.TeamId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }
}

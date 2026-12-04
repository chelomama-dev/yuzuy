using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Yuzuy.Api.Tests;

/// <summary>Tests read raw JSON so they check the wire contract in docs/api.md, not our own DTOs.</summary>
internal static class ApiTestExtensions
{
    public static HttpClient CreateClientForNewUser(this YuzuyApiFixture fixture)
    {
        var id = Guid.NewGuid().ToString("N");
        return fixture.CreateClientForUser($"oid-{id}", $"{id}@getyuzuy.com", "Test User");
    }

    public static async Task<string> CreateTeamAsync(this HttpClient client) =>
        (await client.PostAsync("/api/teams", new { name = "Core API" }, HttpStatusCode.Created)).Id("teamId");

    public static Task<JsonElement> CreateMonitorAsync(this HttpClient client, string teamId, object? body = null) =>
        client.PostAsync($"/api/teams/{teamId}/monitors", body ?? MonitorBody(), HttpStatusCode.Created);

    public static object MonitorBody(
        string name = "API Pagos /health",
        string url = "https://api.example.com/health",
        string? projectId = null) => new { projectId, name, url, httpMethod = "GET", intervalSeconds = 300, timeoutMs = 10000 };

    public static async Task<JsonElement> GetAsync(this HttpClient client, string url, HttpStatusCode expected) =>
        await ReadAsync(await client.GetAsync(url), expected);

    public static async Task<JsonElement> PostAsync(this HttpClient client, string url, object? body, HttpStatusCode expected) =>
        await ReadAsync(await client.PostAsJsonAsync(url, body), expected);

    public static async Task<JsonElement> PatchAsync(this HttpClient client, string url, object body, HttpStatusCode expected) =>
        await ReadAsync(await client.PatchAsJsonAsync(url, body), expected);

    public static async Task DeleteAsync(this HttpClient client, string url, HttpStatusCode expected) =>
        await ReadAsync(await client.DeleteAsync(url), expected);

    public static string Id(this JsonElement element, string property) => element.GetProperty(property).GetString()!;

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Expected {(int)expected}, got {(int)response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonElement.Parse(text);
    }
}

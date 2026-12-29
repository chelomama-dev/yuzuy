using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Tests;

/// <summary>Answers like the API and records what the CLI sent.</summary>
internal sealed class FakeApi : HttpMessageHandler
{
    public const string Token = "yzy_test";
    public const string MonitorId = "11111111-1111-1111-1111-111111111111";

    private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _answers = new()
    {
        ["GET /api/token"] = (HttpStatusCode.OK,
            """{"tokenId":"t","name":"CI","scope":"write","expiresAt":"2027-03-01T00:00:00+00:00","teamId":"team-1","teamName":"Core"}"""),
        ["GET monitors"] = (HttpStatusCode.OK,
            $$"""{"monitors":[{"monitorId":"{{MonitorId}}","name":"Payments","status":"up","url":"https://a.example"}]}"""),
        ["GET heartbeats"] = (HttpStatusCode.OK, """{"heartbeats":[]}"""),
        ["GET incidents?status=open"] = (HttpStatusCode.OK, """{"incidents":[]}""")
    };

    public List<(string Request, string? Token, JsonNode? Body)> Requests { get; } = [];

    /// <summary>Paths are relative to the team unless they start with a slash.</summary>
    public FakeApi Answer(string request, HttpStatusCode status, string body = "")
    {
        _answers[request] = (status, body);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.PathAndQuery.Replace("/api/teams/team-1/", string.Empty).TrimEnd('?');
        var key = $"{request.Method} {path}";
        var body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(ct));
        Requests.Add((key, request.Headers.Authorization?.Parameter, body));
        var (status, text) = _answers.TryGetValue(key, out var answer) ? answer : (HttpStatusCode.NotFound, "");
        return new HttpResponseMessage(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    }
}

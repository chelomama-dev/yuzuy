using System.Net;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Tests;

public sealed class CliTests : IDisposable
{
    private readonly FakeApi _api = new();
    private readonly Dictionary<string, string?> _environment = new() { ["YUZUY_TOKEN"] = FakeApi.Token };
    private readonly string _config = Path.Combine(Path.GetTempPath(), $"yuzuy-cli-{Guid.NewGuid():N}");
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();
    private bool _interactive;

    public void Dispose()
    {
        if (Directory.Exists(_config))
        {
            Directory.Delete(_config, recursive: true);
        }
    }

    [Fact]
    public async Task Login_ChecksTheTokenThenSavesItForTheOwnerOnly()
    {
        _environment.Clear();

        Assert.Equal(0, await RunAsync(["login"], "yzy_saved\n"));
        Assert.Contains("Signed in to Core", _out.ToString());
        Assert.DoesNotContain("yzy_saved", _out.ToString() + _error);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite,
                File.GetUnixFileMode(Path.Combine(_config, "credentials.json")));
        }

        await RunAsync("whoami");
        Assert.Equal("yzy_saved", _api.Requests[^1].Token);

        // The environment wins, so CI never picks up somebody's saved token.
        _environment["YUZUY_TOKEN"] = "yzy_ci";
        await RunAsync("whoami");
        Assert.Equal("yzy_ci", _api.Requests[^1].Token);

        _environment.Clear();
        Assert.Equal(0, await RunAsync("logout"));
        Assert.Equal(ExitCodes.Auth, await RunAsync("whoami"));
    }

    [Fact]
    public async Task Login_WithARejectedToken_SavesNothing()
    {
        _api.Answer("GET /api/token", HttpStatusCode.Unauthorized);

        Assert.Equal(ExitCodes.Auth, await RunAsync(["login"], "yzy_bad\n"));

        Assert.False(Directory.Exists(_config));
    }

    [Theory]
    [InlineData("http://evil.example")]
    [InlineData("not a url")]
    public async Task ApiUrl_ThatWouldSendTheTokenInTheClear_IsRefused(string url)
    {
        _environment["YUZUY_API_URL"] = url;

        Assert.Equal(ExitCodes.Usage, await RunAsync("whoami"));
        Assert.Empty(_api.Requests);
    }

    [Fact]
    public async Task List_PrintsATable_OrTheApiJson()
    {
        await RunAsync("monitors", "list");
        Assert.Contains("Payments", _out.ToString());
        Assert.StartsWith("ID", _out.ToString());

        await RunAsync("monitors", "list", "--json");
        Assert.Equal("Payments", (string?)JsonNode.Parse(_out.ToString())!["monitors"]![0]!["name"]);
    }

    [Fact]
    public async Task Output_NeverLetsRemoteTextControlTheTerminal()
    {
        _api.Answer("GET monitors", HttpStatusCode.OK, """{"monitors":[{"monitorId":"1","name":"a\u001b[2Jb\u009b31m"}]}""");

        await RunAsync("monitors", "list");

        Assert.DoesNotContain('\u001b', _out.ToString());
        Assert.DoesNotContain('\u009b', _out.ToString());
    }

    [Fact]
    public async Task Create_BuildsTheRequestFromFileAndOptions()
    {
        _api.Answer("POST monitors", HttpStatusCode.Created, """{"monitorId":"2","name":"New"}""");
        const string File = """
            {"name":"From file","url":"https://file.example",
             "assertions":[{"type":"jsonPath","target":"$.ok","operator":"equals","expectedValue":"true","severity":"down"}]}
            """;

        Assert.Equal(0, await RunAsync(
            [
                "monitors", "create", "--file", "-", "--url", "https://option.example", "--interval", "10m", "--timeout", "1500ms",
                "-H", "Authorization: Bearer a:b", "-H", "X-Env: test", "--expect-status", "200", "--max-latency", "2s"
            ],
            File));

        var body = _api.Requests[^1].Body!;
        Assert.Equal("From file", (string?)body["name"]);
        Assert.Equal("https://option.example", (string?)body["url"]);
        Assert.Equal("GET", (string?)body["httpMethod"]);
        Assert.Equal(600, (int?)body["intervalSeconds"]);
        Assert.Equal(1500, (int?)body["timeoutMs"]);
        Assert.Equal("Bearer a:b", (string?)body["headers"]!["Authorization"]);
        Assert.Equal(
            ["jsonPath true down", "statusCode 200 down", "maxLatencyMs 2000 degraded"],
            body["assertions"]!.AsArray().Select(a => $"{a!["type"]} {a["expectedValue"]} {a["severity"]}"));
    }

    [Fact]
    public async Task Create_WithOnlyAUrl_IsNamedAfterItsHost()
    {
        _api.Answer("POST monitors", HttpStatusCode.Created, "{}");

        await RunAsync("monitors", "create", "--url", "https://api.example.com/health");

        Assert.Equal("""{"url":"https://api.example.com/health","httpMethod":"GET","name":"api.example.com"}""",
            _api.Requests[^1].Body!.ToJsonString());
    }

    [Fact]
    public async Task AMalformedHeader_IsNotRepeatedInTheError()
    {
        Assert.Equal(ExitCodes.Usage, await RunAsync("monitors", "create", "--url", "https://a.example", "-H", "s3cret"));
        Assert.DoesNotContain("s3cret", _error.ToString());
    }

    [Fact]
    public async Task Update_SendsOnlyWhatChanged()
    {
        _api.Answer($"PATCH monitors/{FakeApi.MonitorId}", HttpStatusCode.OK, "{}");

        await RunAsync("monitors", "update", "payments", "--project", "", "--name", "Renamed");
        Assert.Equal("""{"name":"Renamed","projectId":null}""", _api.Requests[^1].Body!.ToJsonString());

        Assert.Equal(ExitCodes.Usage, await RunAsync("monitors", "update", "payments"));
    }

    [Theory]
    [InlineData("up", 0)]
    [InlineData("degraded", ExitCodes.Unhealthy)]
    [InlineData("down", ExitCodes.Unhealthy)]
    public async Task Check_ExitsWithTheResult(string status, int exitCode)
    {
        _api.Answer($"POST monitors/{FakeApi.MonitorId}/check-now", HttpStatusCode.OK, $$"""{"status":"{{status}}"}""");

        Assert.Equal(exitCode, await RunAsync("monitors", "check", "Payments"));
    }

    [Fact]
    public async Task Status_OnlyFailsWhenAskedTo()
    {
        _api.Answer("GET monitors", HttpStatusCode.OK, """{"monitors":[{"name":"a","status":"down"},{"name":"b","status":"up"}]}""");

        Assert.Equal(0, await RunAsync("status"));
        Assert.Contains("1 down, 1 up", _out.ToString());
        Assert.Equal(ExitCodes.Unhealthy, await RunAsync("status", "--exit-code", "--json"));
        var json = JsonNode.Parse(_out.ToString())!;
        Assert.False((bool)json["healthy"]!);
        Assert.Equal(1, (int?)json["counts"]!["down"]);
    }

    [Fact]
    public async Task Delete_NeedsAConfirmation()
    {
        var delete = $"DELETE monitors/{FakeApi.MonitorId}";
        _api.Answer(delete, HttpStatusCode.NoContent);

        Assert.Equal(ExitCodes.Usage, await RunAsync("monitors", "delete", "Payments"));
        _interactive = true;
        Assert.Equal(ExitCodes.Error, await RunAsync(["monitors", "delete", "Payments"], "n\n"));
        Assert.DoesNotContain(_api.Requests, r => r.Request == delete);

        Assert.Equal(0, await RunAsync(["monitors", "delete", "Payments"], "y\n"));
        _interactive = false;
        Assert.Equal(0, await RunAsync("monitors", "delete", "Payments", "--yes"));
        Assert.Equal(2, _api.Requests.Count(r => r.Request == delete));
    }

    [Fact]
    public async Task AName_ThatIsMissingOrRepeated_IsAnError()
    {
        Assert.Equal(ExitCodes.NotFound, await RunAsync("monitors", "get", "../../me"));
        _api.Answer("GET monitors", HttpStatusCode.OK,
            """{"monitors":[{"monitorId":"1","name":"Same"},{"monitorId":"2","name":"same"}]}""");
        Assert.Equal(ExitCodes.Usage, await RunAsync("monitors", "get", "same"));
        Assert.Contains("1, 2", _error.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, """{"detail":"This access token is read-only."}""", ExitCodes.Auth, "This access token is read-only.")]
    [InlineData(HttpStatusCode.BadRequest, """{"detail":"x","errors":{"url":["Bad URL."]}}""", ExitCodes.Error, "url: Bad URL.")]
    [InlineData(HttpStatusCode.BadGateway, "<html>", ExitCodes.Error, "The API answered with HTTP 502.")]
    public async Task ApiErrors_ReachStderrAsJson(HttpStatusCode status, string body, int exitCode, string message)
    {
        _api.Answer("POST projects", status, body);

        Assert.Equal(exitCode, await RunAsync("projects", "create", "Web", "--json"));

        Assert.Empty(_out.ToString());
        var error = JsonNode.Parse(_error.ToString())!["error"]!;
        Assert.Equal(message, (string?)error["message"]);
        Assert.Equal((int)status, (int?)error["httpStatus"]);
    }

    [Fact]
    public async Task Heartbeat_ShowsTheWholePingUrl()
    {
        _api.Answer("POST heartbeats", HttpStatusCode.Created, """{"monitorId":"3","name":"Backup","pingPath":"/hb/abc"}""");

        await RunAsync("heartbeats", "create", "--name", "Backup", "--every", "1d", "--grace", "30m", "--json");

        Assert.Equal("""{"name":"Backup","periodSeconds":86400,"graceSeconds":1800}""", _api.Requests[^1].Body!.ToJsonString());
        Assert.Equal("https://api.getyuzuy.com/hb/abc", (string?)JsonNode.Parse(_out.ToString())!["pingUrl"]);
    }

    [Theory]
    [InlineData("500ms", 0.5)]
    [InlineData("5m", 300.0)]
    [InlineData("31d", 2678400.0)]
    [InlineData("5", null)]
    [InlineData("-5m", null)]
    [InlineData("99999999d", null)]
    public void Durations_NeedAUnit(string text, double? expected)
    {
        Assert.Equal(expected is not null, Commands.Inputs.TryParseSeconds(text, out var seconds));
        Assert.Equal(expected ?? 0, seconds);
    }

    [Fact]
    public async Task WrongUsage_ExitsWith2()
    {
        Assert.Equal(ExitCodes.Usage, await RunAsync("monitors", "explode"));
        Assert.Equal(ExitCodes.Usage, await RunAsync("heartbeats", "create", "--name", "x", "--every", "soon"));
    }

    [Fact]
    public async Task Skill_OnlyMentionsCommandsThatExist()
    {
        await RunAsync("skill");
        var skill = _out.ToString();
        Assert.StartsWith("---\nname: yuzuy\n", skill);

        var commands = System.Text.RegularExpressions.Regex.Matches(skill, @"yuzuy ((?:monitors|heartbeats|incidents|projects) [a-z-]+|status|whoami|login)");
        Assert.True(commands.Count > 8);
        foreach (var command in commands.Select(m => m.Groups[1].Value).Distinct())
        {
            Assert.True(await RunAsync([.. command.Split(' '), "--help"]) == 0, command);
        }
    }

    private Task<int> RunAsync(params string[] args) => RunAsync(args, string.Empty);

    private Task<int> RunAsync(string[] args, string stdin)
    {
        _out.GetStringBuilder().Clear();
        _error.GetStringBuilder().Clear();
        return CliApp.RunAsync(args, new CliHost(
            _api, new StringReader(stdin), _out, _error, _interactive, () => stdin.Trim(),
            name => _environment.GetValueOrDefault(name), _config));
    }
}

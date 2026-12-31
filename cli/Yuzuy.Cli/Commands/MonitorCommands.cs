using System.CommandLine;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class MonitorCommands
{
    public static Command Create(CommandContext context)
    {
        var monitor = new Argument<string>("monitor") { Description = "Monitor id or name." };
        return CommandContext.Group("monitors", "Manage and check HTTP monitors.",
            List(context),
            Get(context, monitor),
            CreateMonitor(context),
            Update(context, monitor),
            SetPaused(context, monitor, true),
            SetPaused(context, monitor, false),
            Check(context, monitor),
            History(context, monitor),
            Delete(context, monitor));
    }

    private static Command List(CommandContext context)
    {
        var status = new Option<string?>("--status") { Description = "Only monitors with this status." };
        status.AcceptOnlyFromAmong("pending", "up", "degraded", "down", "paused");
        var project = new Option<string?>("--project") { Description = "Only monitors of this project (id or name)." };
        return context.Command("list", "List the team's monitors.", [status, project], async run =>
        {
            List<string> query = [];
            if (run.Args.GetValue(status) is { } wanted)
            {
                query.Add($"status={wanted}");
            }

            if (run.Args.GetValue(project) is { } reference)
            {
                query.Add($"projectId={(await run.ResolveAsync("projects", "projectId", reference)).Id}");
            }

            var result = await run.Api.GetAsync($"monitors?{string.Join('&', query)}", run.Ct);
            run.Output.Write(result, () => run.Output.Table(
                ["ID", "NAME", "STATUS", "LATENCY", "UPTIME 24H", "SSL", "URL"],
                result.Items("monitors").Select(m => new[]
                {
                    m.Text("monitorId"),
                    m.Text("name"),
                    m.Text("status"),
                    Output.Unit(m, "lastTotalMs", " ms"),
                    Output.Unit(m, "uptime24hPercent", "%"),
                    Output.Unit(m, "sslDaysRemaining", " days"),
                    m.Text("url")
                }),
                "No monitors."));
            return ExitCodes.Ok;
        });
    }

    private static Command Get(CommandContext context, Argument<string> monitor) => context.Command(
        "get", "Show a monitor and its assertions.", [monitor], async run =>
        {
            var (id, _) = await run.ResolveAsync("monitors", "monitorId", run.Args.GetValue(monitor)!);
            var detail = await run.Api.GetAsync($"monitors/{id}", run.Ct);
            run.Output.Write(detail, () => WriteDetail(run.Output, detail));
            return ExitCodes.Ok;
        });

    private static Command CreateMonitor(CommandContext context)
    {
        var fields = new MonitorFields();
        var expectStatus = new Option<int?>("--expect-status") { Description = "Down unless the response has this HTTP status. Any 2xx by default." };
        var maxLatency = Inputs.Duration("--max-latency", "Degraded when the response takes longer, e.g. 800ms.");
        var minSslDays = new Option<int?>("--min-ssl-days") { Description = "Degraded when the certificate has fewer days left." };
        return context.Command(
            "create",
            "Create a monitor, from options or from a JSON file with the API's fields (needed for JSONPath, regex and header assertions).",
            [.. fields.All, expectStatus, maxLatency, minSslDays],
            async run =>
            {
                var body = await fields.ReadAsync(run);
                body["httpMethod"] ??= "GET";
                if (body["url"] is null)
                {
                    throw new CliException(ExitCodes.Usage, "--url is required.");
                }

                body["name"] ??= body.Text("url") is var url && Uri.TryCreate(url, UriKind.Absolute, out var parsed) ? parsed.Host : url;

                var assertions = new List<JsonNode>();
                if (run.Args.GetValue(expectStatus) is { } code)
                {
                    assertions.Add(Assertion("statusCode", "equals", code, "down"));
                }

                if (run.Args.GetValue(maxLatency) is { } latency)
                {
                    assertions.Add(Assertion("maxLatencyMs", "lessThanOrEqual", Inputs.Milliseconds(latency, "--max-latency"), "degraded"));
                }

                if (run.Args.GetValue(minSslDays) is { } days)
                {
                    assertions.Add(Assertion("minSslDays", "greaterThanOrEqual", days, "degraded"));
                }

                if (assertions.Count > 0)
                {
                    if (body["assertions"] is not JsonArray list)
                    {
                        body["assertions"] = list = [];
                    }

                    assertions.ForEach(list.Add);
                }

                var created = await run.Api.TeamAsync(HttpMethod.Post, "monitors", body, run.Ct);
                run.Output.Write(created, () => WriteDetail(run.Output, created));
                return ExitCodes.Ok;
            });
    }

    private static Command Update(CommandContext context, Argument<string> monitor)
    {
        var fields = new MonitorFields();
        return context.Command(
            "update",
            "Change only the given fields. Headers and assertions are replaced as a whole; assertions need --file.",
            [monitor, .. fields.All],
            async run =>
            {
                var body = await fields.ReadAsync(run);
                if (body.Count == 0)
                {
                    throw new CliException(ExitCodes.Usage, "Nothing to change.");
                }

                var (id, _) = await run.ResolveAsync("monitors", "monitorId", run.Args.GetValue(monitor)!);
                var updated = await run.Api.TeamAsync(HttpMethod.Patch, $"monitors/{id}", body, run.Ct);
                run.Output.Write(updated, () => WriteDetail(run.Output, updated));
                return ExitCodes.Ok;
            });
    }

    private static Command SetPaused(CommandContext context, Argument<string> monitor, bool paused) => context.Command(
        paused ? "pause" : "resume",
        paused ? "Stop checking a monitor, for example during a deploy." : "Check a paused monitor again.",
        [monitor],
        async run =>
        {
            var updated = await run.SetPausedAsync("monitors", run.Args.GetValue(monitor)!, paused);
            run.Output.Write(updated, () => run.Output.Line($"{(paused ? "Paused" : "Resumed")} {updated.Text("name")}"));
            return ExitCodes.Ok;
        });

    private static Command Check(CommandContext context, Argument<string> monitor) => context.Command(
        "check",
        $"Check a monitor now (10 a day per user). Exits with {ExitCodes.Unhealthy} when it is down or degraded.",
        [monitor],
        async run =>
        {
            var (id, name) = await run.ResolveAsync("monitors", "monitorId", run.Args.GetValue(monitor)!);
            var check = await run.Api.TeamAsync(HttpMethod.Post, $"monitors/{id}/check-now", null, run.Ct);
            run.Output.Write(check, () => run.Output.Fields(
                ("Monitor", name),
                ("Status", check.Text("status")),
                ("HTTP", check.Text("httpStatusCode")),
                ("Total", Output.Unit(check, "totalMs", " ms")),
                ("Error", check.Text("errorSummary"))));
            return StatusCommand.IsUnhealthy(check.Text("status")) ? ExitCodes.Unhealthy : ExitCodes.Ok;
        });

    private static Command History(CommandContext context, Argument<string> monitor)
    {
        var limit = new Option<int>("--limit") { Description = "How many checks, newest first (1-200).", DefaultValueFactory = _ => 20 };
        return context.Command("history", "Show the latest checks of a monitor.", [monitor, limit], async run =>
        {
            var (id, _) = await run.ResolveAsync("monitors", "monitorId", run.Args.GetValue(monitor)!);
            var result = await run.Api.GetAsync($"monitors/{id}/checks?limit={run.Args.GetValue(limit)}", run.Ct);
            run.Output.Write(result, () => run.Output.Table(
                ["TIME", "STATUS", "HTTP", "TOTAL", "TTFB", "ERROR"],
                result.Items("checks").Select(c => new[]
                {
                    Output.Time(c, "executedAt"),
                    c.Text("status"),
                    c.Text("httpStatusCode"),
                    Output.Unit(c, "totalMs", " ms"),
                    Output.Unit(c, "ttfbMs", " ms"),
                    c.Text("errorSummary").ReplaceLineEndings(" ")
                }),
                "No checks yet."));
            return ExitCodes.Ok;
        });
    }

    private static Command Delete(CommandContext context, Argument<string> monitor) => context.Command(
        "delete", "Delete a monitor with its history and incidents.", [monitor, CommandContext.Yes], async run =>
        {
            var (id, name) = await run.ResolveAsync("monitors", "monitorId", run.Args.GetValue(monitor)!);
            run.Confirm($"Delete the monitor '{name}' with its history and incidents?");
            await run.Api.TeamAsync(HttpMethod.Delete, $"monitors/{id}", null, run.Ct);
            run.Output.Write(new JsonObject { ["deleted"] = id }, () => run.Output.Line($"Deleted {name}"));
            return ExitCodes.Ok;
        });

    private static JsonObject Assertion(string type, string op, int expected, string severity) => new()
    {
        ["type"] = type,
        ["operator"] = op,
        ["expectedValue"] = expected.ToString(CultureInfo.InvariantCulture),
        ["severity"] = severity
    };

    private static void WriteDetail(Output output, JsonObject m)
    {
        output.Fields(
            ("ID", m.Text("monitorId")),
            ("Name", m.Text("name")),
            ("Request", $"{m.Text("httpMethod")} {m.Text("url")}"),
            ("Status", m.Text("status")),
            ("Every", Output.Unit(m, "intervalSeconds", " s")),
            ("Timeout", Output.Unit(m, "timeoutMs", " ms")),
            ("Headers", string.Join(", ", (m["headerNames"] as JsonArray ?? []).Select(h => h?.ToString()))),
            ("Body", m.Flag("hasBody") ? "yes" : "no"),
            ("Last check", Output.Time(m, "lastCheckedAt")),
            ("Latency", Output.Unit(m, "lastTotalMs", " ms")),
            ("Uptime 24h", Output.Unit(m, "uptime24hPercent", "%")),
            ("SSL expires", Output.Time(m, "sslExpiresAt")),
            ("Blocked in Spain", m["blockedInSpainBy"] is JsonArray blocked
                ? blocked.Count == 0 ? "no" : string.Join(", ", blocked.Select(o => o?.ToString()))
                : "unknown"));
        foreach (var a in m.Items("assertions"))
        {
            output.Line($"  {a.Text("severity")} unless {a.Text("type")} {a.Text("target")} {a.Text("operator")} {a.Text("expectedValue")}"
                .Replace("  ", " ").TrimEnd());
        }
    }

    /// <summary>The options <c>create</c> and <c>update</c> share.</summary>
    private sealed class MonitorFields
    {
        private readonly Option<string?> _file = new("--file", "-f")
        {
            Description = "JSON file with the API's fields, or - for stdin. Options win over it."
        };

        private readonly Option<string?> _name = new("--name") { Description = "Name. The host of the URL by default." };
        private readonly Option<string?> _url = new("--url") { Description = "http or https URL to check." };
        private readonly Option<string?> _method = new("--method") { Description = "HTTP method. GET by default." };
        private readonly Option<double?> _interval = Inputs.Duration("--interval", "How often to check, from 5m to 1d.");
        private readonly Option<double?> _timeout = Inputs.Duration("--timeout", "How long to wait, from 1s to 30s.");
        private readonly Option<string?> _project = new("--project") { Description = "Project id or name; empty for none." };

        private readonly Option<string[]> _headers = new("--header", "-H")
        {
            Description = "Header as 'Name: value', repeatable. Stored encrypted and never shown again."
        };

        private readonly Option<string?> _body = new("--body") { Description = "Request body, or @file to read it from a file (@- for stdin)." };

        public IEnumerable<Option> All => [_file, _name, _url, _method, _interval, _timeout, _project, _headers, _body];

        public async Task<JsonObject> ReadAsync(CommandRun run)
        {
            var args = run.Args;
            var file = args.GetValue(_file);
            var requestBody = args.GetValue(_body);
            if (file == "-" && requestBody == "@-")
            {
                throw new CliException(ExitCodes.Usage, "Only one of --file and --body can read stdin.");
            }

            var body = file is null ? [] : await Inputs.ReadJsonAsync(run.Host, file, run.Ct);
            foreach (var (option, field) in new[] { (_name, "name"), (_url, "url"), (_method, "httpMethod") })
            {
                if (args.GetValue(option) is { } value)
                {
                    body[field] = value;
                }
            }

            if (args.GetValue(_interval) is { } interval)
            {
                body["intervalSeconds"] = Inputs.Whole(interval, "--interval");
            }

            if (args.GetValue(_timeout) is { } timeout)
            {
                body["timeoutMs"] = Inputs.Milliseconds(timeout, "--timeout");
            }

            if (args.GetValue(_headers) is { Length: > 0 } headers)
            {
                var values = new JsonObject();
                foreach (var header in headers)
                {
                    // The message doesn't repeat the header: it may be a secret, and this may be a CI log.
                    if (header.Split(':', 2) is not [var name, var value] || !values.TryAdd(name.Trim(), value.Trim()))
                    {
                        throw new CliException(ExitCodes.Usage, "--header must be 'Name: value', once per name.");
                    }
                }

                body["headers"] = values;
            }

            if (requestBody is not null)
            {
                body["body"] = requestBody.StartsWith('@')
                    ? await Inputs.ReadFileAsync(run.Host, requestBody[1..], run.Ct)
                    : requestBody;
            }

            await Inputs.SetProjectAsync(run, _project, body);
            return body;
        }
    }
}

using System.CommandLine;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class HeartbeatCommands
{
    public static Command Create(CommandContext context)
    {
        var heartbeat = new Argument<string>("heartbeat") { Description = "Heartbeat id or name." };
        return CommandContext.Group("heartbeats", "Watch cron jobs, backups and pipelines that call a URL when they finish.",
            List(context),
            Get(context, heartbeat),
            Save(context, null),
            Save(context, heartbeat),
            SetPaused(context, heartbeat, true),
            SetPaused(context, heartbeat, false),
            History(context, heartbeat),
            RotateUrl(context, heartbeat),
            Delete(context, heartbeat));
    }

    private static Command List(CommandContext context) => context.Command(
        "list", "List the team's heartbeats.", [], async run =>
        {
            var result = await run.Api.GetAsync("heartbeats", run.Ct);
            run.Output.Write(result, () => run.Output.Table(
                ["ID", "NAME", "STATUS", "EVERY", "GRACE", "LAST PING", "DUE BEFORE"],
                result.Items("heartbeats").Select(h => new[]
                {
                    h.Text("monitorId"),
                    h.Text("name"),
                    h.Text("status"),
                    Output.Unit(h, "periodSeconds", " s"),
                    Output.Unit(h, "graceSeconds", " s"),
                    Output.Time(h, "lastPingAt"),
                    Output.Time(h, "nextPingDueAt")
                }),
                "No heartbeats."));
            return ExitCodes.Ok;
        });

    private static Command Get(CommandContext context, Argument<string> heartbeat) => context.Command(
        "get", "Show a heartbeat and, with a write token, the URL its job must call.", [heartbeat], async run =>
        {
            var (id, _) = await run.ResolveAsync("heartbeats", "monitorId", run.Args.GetValue(heartbeat)!);
            WriteDetail(run, await run.Api.GetAsync($"heartbeats/{id}", run.Ct));
            return ExitCodes.Ok;
        });

    /// <summary><c>create</c> without an argument, <c>update</c> with one.</summary>
    private static Command Save(CommandContext context, Argument<string>? heartbeat)
    {
        var name = new Option<string?>("--name") { Description = "Name of the job.", Required = heartbeat is null };
        var every = Inputs.Duration("--every", "How often the job runs, from 5m to 31d.");
        every.Required = heartbeat is null;
        var grace = Inputs.Duration("--grace", "How late it can be before the alert, from 1m to 7d. 5m by default.");
        var project = new Option<string?>("--project") { Description = "Project id or name; empty for none." };
        IEnumerable<Symbol> symbols = [name, every, grace, project];
        return context.Command(
            heartbeat is null ? "create" : "update",
            heartbeat is null ? "Create a heartbeat and show the URL its job must call." : "Change only the given fields.",
            heartbeat is null ? symbols : symbols.Prepend(heartbeat),
            async run =>
            {
                var body = new JsonObject();
                if (run.Args.GetValue(name) is { } text)
                {
                    body["name"] = text;
                }

                if (run.Args.GetValue(every) is { } period)
                {
                    body["periodSeconds"] = Inputs.Whole(period, "--every");
                }

                if (run.Args.GetValue(grace) is { } margin)
                {
                    body["graceSeconds"] = Inputs.Whole(margin, "--grace");
                }

                await Inputs.SetProjectAsync(run, project, body);
                if (heartbeat is null)
                {
                    WriteDetail(run, await run.Api.TeamAsync(HttpMethod.Post, "heartbeats", body, run.Ct));
                    return ExitCodes.Ok;
                }

                if (body.Count == 0)
                {
                    throw new CliException(ExitCodes.Usage, "Nothing to change.");
                }

                var (id, _) = await run.ResolveAsync("heartbeats", "monitorId", run.Args.GetValue(heartbeat)!);
                WriteDetail(run, await run.Api.TeamAsync(HttpMethod.Patch, $"heartbeats/{id}", body, run.Ct));
                return ExitCodes.Ok;
            });
    }

    private static Command SetPaused(CommandContext context, Argument<string> heartbeat, bool paused) => context.Command(
        paused ? "pause" : "resume",
        paused ? "Stop expecting pings." : "Expect pings again.",
        [heartbeat],
        async run =>
        {
            var updated = await run.SetPausedAsync("heartbeats", run.Args.GetValue(heartbeat)!, paused);
            run.Output.Write(updated, () => run.Output.Line($"{(paused ? "Paused" : "Resumed")} {updated.Text("name")}"));
            return ExitCodes.Ok;
        });

    private static Command History(CommandContext context, Argument<string> heartbeat)
    {
        var limit = new Option<int>("--limit") { Description = "How many events, newest first.", DefaultValueFactory = _ => 20 };
        return context.Command("history", "Show the latest pings, failures and missed deadlines.", [heartbeat, limit], async run =>
        {
            var (id, _) = await run.ResolveAsync("heartbeats", "monitorId", run.Args.GetValue(heartbeat)!);
            var result = await run.Api.GetAsync($"heartbeats/{id}/events?limit={run.Args.GetValue(limit)}", run.Ct);
            run.Output.Write(result, () => run.Output.Table(
                ["TIME", "STATUS", "ERROR"],
                result.Items("events").Select(e => new[]
                {
                    Output.Time(e, "occurredAt"), e.Text("status"), e.Text("errorSummary").ReplaceLineEndings(" ")
                }),
                "No pings yet."));
            return ExitCodes.Ok;
        });
    }

    private static Command RotateUrl(CommandContext context, Argument<string> heartbeat) => context.Command(
        "rotate-url", "Replace the ping URL. The current one stops working at once.", [heartbeat, CommandContext.Yes], async run =>
        {
            var (id, name) = await run.ResolveAsync("heartbeats", "monitorId", run.Args.GetValue(heartbeat)!);
            run.Confirm($"Replace the ping URL of '{name}'? The job will need the new one.");
            WriteDetail(run, await run.Api.TeamAsync(HttpMethod.Post, $"heartbeats/{id}/rotate-token", null, run.Ct));
            return ExitCodes.Ok;
        });

    private static Command Delete(CommandContext context, Argument<string> heartbeat) => context.Command(
        "delete", "Delete a heartbeat with its history and incidents.", [heartbeat, CommandContext.Yes], async run =>
        {
            var (id, name) = await run.ResolveAsync("heartbeats", "monitorId", run.Args.GetValue(heartbeat)!);
            run.Confirm($"Delete the heartbeat '{name}' with its history and incidents?");
            await run.Api.TeamAsync(HttpMethod.Delete, $"heartbeats/{id}", null, run.Ct);
            run.Output.Write(new JsonObject { ["deleted"] = id }, () => run.Output.Line($"Deleted {name}"));
            return ExitCodes.Ok;
        });

    private static void WriteDetail(CommandRun run, JsonObject h)
    {
        // The API gives a path; people and scripts need the whole URL.
        var url = h.Text("pingPath") is { Length: > 0 } path ? new Uri(new Credentials(run.Host).ApiUrl(), path).ToString() : null;
        h["pingUrl"] = url;
        run.Output.Write(h, () =>
        {
            run.Output.Fields(
                ("ID", h.Text("monitorId")),
                ("Name", h.Text("name")),
                ("Status", h.Text("status")),
                ("Every", Output.Unit(h, "periodSeconds", " s")),
                ("Grace", Output.Unit(h, "graceSeconds", " s")),
                ("Last ping", Output.Time(h, "lastPingAt")),
                ("Due before", Output.Time(h, "nextPingDueAt")),
                ("Ping URL", url ?? "(hidden: needs a write token)"));
            if (url is not null)
            {
                run.Output.Line();
                run.Output.Line("Call it with POST when the job finishes, or POST to the same URL plus /fail when it fails.");
            }
        });
    }
}

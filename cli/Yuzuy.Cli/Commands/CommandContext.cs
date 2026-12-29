using System.CommandLine;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

/// <summary>What one running command needs.</summary>
internal sealed record CommandRun(CliHost Host, ParseResult Args, Output Output, ApiClient Api, CancellationToken Ct)
{
    /// <summary>Asks before something that can't be undone. Without a person to ask, <c>--yes</c> is required.</summary>
    public void Confirm(string question)
    {
        if (Args.GetValue(CommandContext.Yes))
        {
            return;
        }

        if (!Host.IsInteractive)
        {
            throw new CliException(ExitCodes.Usage, $"{question} Pass --yes to confirm.");
        }

        Output.Prompt($"{question} [y/N] ");
        if (Host.In.ReadLine()?.Trim().ToLowerInvariant() is not ("y" or "yes"))
        {
            throw new CliException(ExitCodes.Error, "Cancelled.");
        }
    }

    /// <summary>Finds one item by id, or by name when only one has it. Returns its id and name.</summary>
    public async Task<(string Id, string Name)> ResolveAsync(string kind, string idProperty, string reference)
    {
        // An id still goes through the list: the path must only ever get an id the API gave us.
        var items = (await Api.GetAsync(kind, Ct)).Items(kind);
        var singular = kind[..^1];
        var matches = items.Where(i => string.Equals(i.Text(idProperty), reference, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
        {
            matches = items.Where(i => string.Equals(i.Text("name"), reference, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return matches.Count switch
        {
            1 => (matches[0].Text(idProperty), matches[0].Text("name")),
            0 => throw new CliException(ExitCodes.NotFound, $"There is no {singular} '{reference}' in this team."),
            _ => throw new CliException(
                ExitCodes.Usage,
                $"{matches.Count} {kind} are called '{reference}'. Use an id: {string.Join(", ", matches.Select(m => m.Text(idProperty)))}")
        };
    }

    public async Task<JsonObject> SetPausedAsync(string kind, string reference, bool paused)
    {
        var (id, _) = await ResolveAsync(kind, "monitorId", reference);
        return await Api.TeamAsync(HttpMethod.Patch, $"{kind}/{id}", new JsonObject { ["isPaused"] = paused }, Ct);
    }
}

internal sealed class CommandContext(CliHost host, Option<bool> json)
{
    public static readonly Option<bool> Yes = new("--yes", "-y") { Description = "Don't ask for confirmation." };

    public CliHost Host { get; } = host;

    public Output OutputFor(ParseResult args) => new(Host.Out, Host.Error, args.GetValue(json));

    /// <summary>A command that calls the API with the current token.</summary>
    public Command Command(string name, string description, IEnumerable<Symbol> symbols, Func<CommandRun, Task<int>> run)
    {
        var command = new Command(name, description);
        foreach (var symbol in symbols)
        {
            if (symbol is Argument argument)
            {
                command.Add(argument);
            }
            else
            {
                command.Add((Option)symbol);
            }
        }

        command.SetAction(async (args, ct) =>
        {
            var credentials = new Credentials(Host);
            using var api = new ApiClient(Host.Http, credentials.ApiUrl(), credentials.RequireToken());
            return await run(new CommandRun(Host, args, OutputFor(args), api, ct));
        });
        return command;
    }

    public static Command Group(string name, string description, params Command[] commands)
    {
        var group = new Command(name, description);
        foreach (var command in commands)
        {
            group.Add(command);
        }

        return group;
    }
}

using System.CommandLine;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli.Commands;

internal static class AccountCommands
{
    private const string TokensPage = "https://app.getyuzuy.com/access-tokens";

    public static Command Login(CommandContext context)
    {
        var command = new Command(
            "login", $"Save an access token created at {TokensPage}. Reads it from stdin when piped.");
        command.SetAction(async (args, ct) =>
        {
            var output = context.OutputFor(args);
            var credentials = new Credentials(context.Host);

            // There is no --token option: it would end up in the shell history and the process list.
            string? token;
            if (context.Host.IsInteractive)
            {
                output.Note($"Create an access token at {TokensPage}");
                output.Prompt("Paste it here (it won't be shown): ");
                token = context.Host.ReadSecret();
            }
            else
            {
                token = context.Host.In.ReadLine();
            }

            token = token?.Trim();
            if (string.IsNullOrEmpty(token))
            {
                throw new CliException(ExitCodes.Usage, "No access token was given.");
            }

            using var api = new ApiClient(context.Host.Http, credentials.ApiUrl(), token);
            var current = await api.GetCurrentTokenAsync(ct);
            credentials.Save(token);

            if (!string.IsNullOrWhiteSpace(context.Host.GetEnvironmentVariable(Credentials.TokenVariable)))
            {
                output.Note($"{Credentials.TokenVariable} is set, and wins over the saved token.");
            }

            output.Write(current, () => output.Line(
                $"Signed in to {current.Text("teamName")} with '{current.Text("name")}' ({current.Text("scope")})."));
            return ExitCodes.Ok;
        });
        return command;
    }

    public static Command Logout(CommandContext context)
    {
        var command = new Command("logout", $"Forget the saved access token. Revoke it at {TokensPage}.");
        command.SetAction(args =>
        {
            var output = context.OutputFor(args);
            var deleted = new Credentials(context.Host).Delete();
            output.Write(new JsonObject { ["signedOut"] = deleted }, () => output.Line(deleted
                ? $"Signed out. The token still works until you revoke it at {TokensPage}"
                : "There was no saved token."));
            return ExitCodes.Ok;
        });
        return command;
    }

    public static Command WhoAmI(CommandContext context) => context.Command(
        "whoami", "Show the current access token, its team and when it expires.", [], async run =>
        {
            var current = await run.Api.GetCurrentTokenAsync(run.Ct);
            run.Output.Write(current, () => run.Output.Fields(
                ("Team", current.Text("teamName")),
                ("Token", current.Text("name")),
                ("Scope", current.Text("scope")),
                ("Expires", Output.Time(current, "expiresAt"))));
            return ExitCodes.Ok;
        });
}

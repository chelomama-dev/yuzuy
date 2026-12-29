using System.CommandLine;
using System.Reflection;
using Yuzuy.Cli.Commands;

namespace Yuzuy.Cli;

internal static class CliApp
{
    public static readonly string Version = typeof(CliApp).Assembly.GetName().Version!.ToString(3);

    public static async Task<int> RunAsync(string[] args, CliHost host)
    {
        var json = new Option<bool>("--json")
        {
            Description = "Print the API's JSON instead of text. Errors are JSON too, on stderr.",
            Recursive = true
        };
        var context = new CommandContext(host, json);
        var root = new RootCommand("Monitor APIs, websites and jobs with Yuzuy (https://getyuzuy.com).")
        {
            json,
            AccountCommands.Login(context),
            AccountCommands.Logout(context),
            AccountCommands.WhoAmI(context),
            StatusCommand.Create(context),
            MonitorCommands.Create(context),
            HeartbeatCommands.Create(context),
            IncidentCommands.Create(context),
            ProjectCommands.Create(context),
            SkillCommand.Create(context)
        };

        var parsed = root.Parse(args);
        var configuration = new InvocationConfiguration
        {
            Output = host.Out,
            Error = host.Error,
            EnableDefaultExceptionHandler = false
        };
        if (parsed.Errors.Count > 0)
        {
            await parsed.InvokeAsync(configuration);
            return ExitCodes.Usage;
        }

        try
        {
            return await parsed.InvokeAsync(configuration);
        }
        catch (CliException e)
        {
            new Output(host.Out, host.Error, parsed.GetValue(json)).Failure(e);
            return e.ExitCode;
        }
        catch (OperationCanceledException)
        {
            return 130; // Ctrl+C, like a shell reports it.
        }
    }

    public static string ReadSkill()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SKILL.md")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

using System.CommandLine;

namespace Yuzuy.Cli.Commands;

internal static class SkillCommand
{
    /// <summary>Inside the binary, so the instructions always match the commands it has.</summary>
    public static Command Create(CommandContext context)
    {
        var command = new Command(
            "skill",
            "Print the agent skill for this version. For Claude Code: mkdir -p ~/.claude/skills/yuzuy && "
            + "yuzuy skill > ~/.claude/skills/yuzuy/SKILL.md");
        command.SetAction(_ =>
        {
            context.Host.Out.Write(CliApp.ReadSkill());
            return ExitCodes.Ok;
        });
        return command;
    }
}

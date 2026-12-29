namespace Yuzuy.Cli;

/// <summary>Part of the CLI's contract: scripts and agents branch on these.</summary>
internal static class ExitCodes
{
    public const int Ok = 0;
    public const int Error = 1;
    public const int Usage = 2;
    public const int Auth = 3;
    public const int NotFound = 4;

    /// <summary>The command worked, and what it looked at is down or degraded.</summary>
    public const int Unhealthy = 5;
}

internal sealed class CliException(int exitCode, string message, int? httpStatus = null) : Exception(message)
{
    public int ExitCode { get; } = exitCode;

    public int? HttpStatus { get; } = httpStatus;
}

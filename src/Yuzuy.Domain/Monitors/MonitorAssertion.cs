namespace Yuzuy.Domain.Monitors;

public sealed class MonitorAssertion
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid MonitorId { get; init; }

    /// <summary>Zero-based order in which the team defined the assertion.</summary>
    public int Position { get; init; }

    public AssertionType Type { get; init; }

    public string? Target { get; init; }

    public AssertionOperator Operator { get; init; }

    public string? ExpectedValue { get; init; }

    public AssertionSeverity Severity { get; init; }
}

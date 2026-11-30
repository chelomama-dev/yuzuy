namespace Yuzuy.Application.Checks;

/// <summary>Performs one outbound request. Expected failures come back in the outcome, not as exceptions.</summary>
public interface ICheckRunner
{
    Task<CheckOutcome> RunAsync(CheckRequest request, CancellationToken ct);
}

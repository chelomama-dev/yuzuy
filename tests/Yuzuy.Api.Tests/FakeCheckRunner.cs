using System.Collections.Concurrent;
using Yuzuy.Application.Checks;

namespace Yuzuy.Api.Tests;

internal sealed class FakeCheckRunner : ICheckRunner
{
    public CheckOutcome Next { get; set; } = new() { HttpStatusCode = 200, TotalMs = 1 };

    /// <summary>Outcomes returned before falling back to <see cref="Next"/>.</summary>
    public ConcurrentQueue<CheckOutcome> Sequence { get; } = new();

    public CheckRequest? LastRequest { get; private set; }

    public ConcurrentQueue<string> Urls { get; } = new();

    public string? ThrowsForUrl { get; set; }

    public Func<Task>? During { get; set; }

    public Func<CancellationToken, Task>? DuringCancellable { get; set; }

    public async Task<CheckOutcome> RunAsync(CheckRequest request, CancellationToken ct)
    {
        LastRequest = request;
        Urls.Enqueue(request.Url);
        if (During is not null)
        {
            await During();
        }

        if (DuringCancellable is not null)
        {
            await DuringCancellable(ct);
        }

        if (request.Url == ThrowsForUrl)
        {
            throw new InvalidOperationException("secret-in-exception");
        }

        return Sequence.TryDequeue(out var outcome) ? outcome : Next;
    }
}

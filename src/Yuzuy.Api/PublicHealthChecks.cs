using Yuzuy.Application.Common;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api;

/// <summary>
/// A health check for monitors, open to anyone. These aren't part of <c>/health</c>, which is the readiness probe: a
/// database failure would take every replica out and turn clear errors into an unreachable API.
/// </summary>
public abstract class PublicHealthCheck(IServiceScopeFactory scopes, TimeProvider clock)
{
    /// <summary>Every caller shares one query in this time, whatever its result.</summary>
    public static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly Lock _lock = new();
    private Task<bool>? _check;
    private DateTimeOffset _startedAt;

    public Task<bool> IsHealthyAsync()
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            if (_check is null || (_check.IsCompleted && now - _startedAt >= CacheTime))
            {
                _startedAt = now;
                // Not tied to a request: the caller that started it may leave while others wait.
                _check = Task.Run(RunAsync);
            }

            return _check;
        }
    }

    protected abstract Task<bool> CheckAsync(IServiceProvider services, CancellationToken ct);

    private async Task<bool> RunAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(Timeout);
            await using var scope = scopes.CreateAsyncScope();
            return await CheckAsync(scope.ServiceProvider, timeout.Token);
        }
        catch (Exception)
        {
            // Any reason counts as down. EF logs the details; the answer is public and must not carry them.
            return false;
        }
    }
}

public sealed class DatabaseHealth(IServiceScopeFactory scopes, TimeProvider clock) : PublicHealthCheck(scopes, clock)
{
    public const string Path = "/health/database";

    // Runs a query, so a dead pooled connection doesn't pass for a working one.
    protected override Task<bool> CheckAsync(IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<YuzuyDbContext>().Database.CanConnectAsync(ct);
}

/// <summary>
/// The worker has no public address, so it's judged by its work: it looks for due monitors every few seconds, and one
/// that stays due for long means that nobody is checking. The time of the last check wouldn't do, because with few
/// monitors, or only daily ones, a long silence is normal.
/// </summary>
public sealed class WorkerHealth(IServiceScopeFactory scopes, TimeProvider clock) : PublicHealthCheck(scopes, clock)
{
    public const string Path = "/health/worker";

    /// <summary>Well above a check lease, a deploy or a restart.</summary>
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(15);

    private readonly TimeProvider _clock = clock;

    protected override async Task<bool> CheckAsync(IServiceProvider services, CancellationToken ct)
    {
        var nextDueAt = await services.GetRequiredService<ICheckStore>().GetNextDueAtAsync(ct);
        return nextDueAt is null || _clock.GetUtcNow() - nextDueAt <= MaxDelay;
    }
}

public static class PublicHealthEndpoints
{
    public static IEndpointRouteBuilder MapPublicHealthChecks(this IEndpointRouteBuilder app)
    {
        app.MapGet(DatabaseHealth.Path, (DatabaseHealth health) => AnswerAsync(health));
        app.MapGet(WorkerHealth.Path, (WorkerHealth health) => AnswerAsync(health));
        return app;
    }

    private static async Task<IResult> AnswerAsync(PublicHealthCheck health) => await health.IsHealthyAsync()
        ? Results.Text("Healthy")
        : Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable);
}

using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api;

/// <summary>
/// <c>GET /health/database</c>, for monitors. It isn't part of <c>/health</c>, which is the readiness probe: a database
/// failure would take every replica out and turn clear errors into an unreachable API.
/// </summary>
public sealed class DatabaseHealth(IServiceScopeFactory scopes, TimeProvider clock)
{
    public const string Path = "/health/database";

    /// <summary>Anyone can call it, so every caller shares one query in this time, whatever its result.</summary>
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
                _check = Task.Run(CheckAsync);
            }

            return _check;
        }
    }

    private async Task<bool> CheckAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(Timeout);
            await using var scope = scopes.CreateAsyncScope();
            // Runs a query, so a dead pooled connection doesn't pass for a working one.
            return await scope.ServiceProvider.GetRequiredService<YuzuyDbContext>().Database.CanConnectAsync(timeout.Token);
        }
        catch (Exception)
        {
            // Any reason counts as down. EF logs the details; the answer is public and must not carry them.
            return false;
        }
    }
}

public static class DatabaseHealthEndpoint
{
    public static IEndpointRouteBuilder MapDatabaseHealth(this IEndpointRouteBuilder app)
    {
        app.MapGet(DatabaseHealth.Path, async (DatabaseHealth health) => await health.IsHealthyAsync()
            ? Results.Text("Healthy")
            : Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable));
        return app;
    }
}

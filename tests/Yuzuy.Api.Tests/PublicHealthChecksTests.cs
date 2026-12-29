using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class PublicHealthChecksTests(YuzuyApiFixture fixture)
{
    [Fact]
    public async Task WorkingDatabase_IsHealthy_AndQueriedOnceForEveryone()
    {
        var connections = new ConnectionCounter();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<YuzuyDbContext>(options => options.AddInterceptors(connections))));
        using var client = factory.CreateClient();
        connections.Reset();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => client.GetAsync(DatabaseHealth.Path)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal("Healthy", await responses[0].Content.ReadAsStringAsync());
        Assert.Equal(1, connections.Opened);
    }

    [Fact]
    public async Task BrokenDatabase_Is503WithoutDetails_AndDoesNotAffectTheProbe()
    {
        await using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.ConfigureDbContext<YuzuyDbContext>(options => options.AddInterceptors(new BrokenConnection()));
        }));
        // The API migrates at startup, so it can only break afterwards.
        BrokenConnection.IsBroken = false;
        using var client = factory.CreateClient();
        BrokenConnection.IsBroken = true;

        foreach (var path in new[] { DatabaseHealth.Path, WorkerHealth.Path })
        {
            var response = await client.GetAsync(path);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Theory]
    [InlineData(null, false, true)] // no monitors
    [InlineData(-60, false, true)] // next check in an hour
    [InlineData(14, false, true)]
    [InlineData(16, false, false)]
    [InlineData(16, true, true)] // nobody has to check a paused monitor
    public async Task Worker_IsUnhealthy_WhenAnActiveMonitorStaysDue(int? minutesLate, bool isPaused, bool isHealthy)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        // It looks at every team's monitors (the collection runs its tests one at a time).
        await db.Monitors.ExecuteDeleteAsync();
        if (minutesLate is not null)
        {
            using var user = fixture.CreateClientForNewUser();
            await user.CreateMonitorAsync(await user.CreateTeamAsync());
            var dueAt = DateTimeOffset.UtcNow.AddMinutes(-minutesLate.Value);
            await db.Monitors.ExecuteUpdateAsync(s => s
                .SetProperty(m => m.NextRunAtUtc, dueAt)
                .SetProperty(m => m.IsPaused, isPaused));
        }

        // Not the shared one, which may have another test's answer cached.
        var health = new WorkerHealth(fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);

        Assert.Equal(isHealthy, await health.IsHealthyAsync());
        // Leaves no late monitor behind for other tests.
        await db.Monitors.ExecuteDeleteAsync();
    }

    private sealed class ConnectionCounter : DbConnectionInterceptor
    {
        private int _opened;

        public int Opened => _opened;

        public void Reset() => _opened = 0;

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData data, InterceptionResult result, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _opened);
            return ValueTask.FromResult(result);
        }
    }

    private sealed class BrokenConnection : DbConnectionInterceptor
    {
        public static volatile bool IsBroken;

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData data, InterceptionResult result, CancellationToken ct = default) =>
            IsBroken ? throw new InvalidOperationException("secret-server is down") : ValueTask.FromResult(result);
    }
}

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
public sealed class DatabaseHealthTests(YuzuyApiFixture fixture)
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

        var response = await client.GetAsync(DatabaseHealth.Path);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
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

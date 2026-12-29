using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Yuzuy.Api.Auth;
using Yuzuy.Infrastructure.Persistence;

namespace Yuzuy.Api.Tests;

public sealed class YuzuyApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // Many tests start their own API, and each one would watch its settings files until Linux runs out of
        // inotify instances (128 per user by default).
        Environment.SetEnvironmentVariable("DOTNET_hostBuilder__reloadConfigOnChange", "false");

        await _sqlContainer.StartAsync();

        var connectionString = _sqlContainer.GetConnectionString();

        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:yuzuydb", connectionString);
                // Override local dotnet user-secrets so integration tests always run with DevHeaders and logging FCM.
                builder.UseSetting("Entra:TenantId", "");
                builder.UseSetting("Entra:ClientId", "");
                builder.UseSetting("Firebase:CredentialsPath", "");
                builder.UseSetting("Firebase:CredentialsJson", "");
            });

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YuzuyDbContext>();
        await db.Database.MigrateAsync();
    }

    public HttpClient CreateAnonymousClient() => Factory.CreateClient();

    public HttpClient CreateClientForUser(string oid, string email, string displayName) =>
        CreateClientForUser(Factory, oid, email, displayName);

    public static HttpClient CreateClientForUser(
        WebApplicationFactory<Program> factory,
        string oid,
        string email,
        string displayName)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(DevHeaderAuthHandler.UserIdHeader, oid);
        client.DefaultRequestHeaders.Add(DevHeaderAuthHandler.UserEmailHeader, email);
        client.DefaultRequestHeaders.Add(DevHeaderAuthHandler.UserNameHeader, displayName);
        return client;
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        await _sqlContainer.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestCollection : ICollectionFixture<YuzuyApiFixture>
{
    public const string Name = "ApiTests";
}

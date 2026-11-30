using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Infrastructure.Checks;
using Yuzuy.Infrastructure.Persistence;
using Yuzuy.Infrastructure.Security;

namespace Yuzuy.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);

        var connectionString = configuration.GetConnectionString("yuzuydb");
        services.AddDbContext<YuzuyDbContext>(options =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseSqlServer(connectionString);
            }
        });

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IMonitorRepository, MonitorRepository>();
        services.AddScoped<ICheckStore, CheckStore>();

        services.AddSecretProtection(configuration);
        services.AddSingleton<ICheckAddressPolicy, PublicAddressPolicy>();
        services.AddSingleton<ICheckRunner, SocketsHttpCheckRunner>();

        return services;
    }

    /// <summary>
    /// The API and the worker share one key ring in SQL Server. In Azure, <c>DataProtection:KeyVaultKeyId</c> must
    /// point to a Key Vault key that wraps it; without one, whoever can read the database can decrypt monitor secrets.
    /// </summary>
    private static void AddSecretProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var dataProtection = services.AddDataProtection()
            .SetApplicationName("Yuzuy")
            .PersistKeysToDbContext<YuzuyDbContext>();

        var keyVaultKeyId = configuration["DataProtection:KeyVaultKeyId"];
        if (!string.IsNullOrWhiteSpace(keyVaultKeyId))
        {
            dataProtection.ProtectKeysWithAzureKeyVault(new Uri(keyVaultKeyId), new DefaultAzureCredential());
        }

        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
    }
}

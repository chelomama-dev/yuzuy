using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Infrastructure.Checks;
using Yuzuy.Infrastructure.Notifications;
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
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IMonitorStatsRepository, MonitorStatsRepository>();
        services.AddScoped<IAlertRecipientRepository, AlertRecipientRepository>();

        services.AddSecretProtection(configuration);
        services.AddPushNotifications(configuration);
        services.AddSingleton<ICheckAddressPolicy, PublicAddressPolicy>();
        services.AddSingleton<ICheckRunner, SocketsHttpCheckRunner>();

        return services;
    }

    private static void AddPushNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        var credentialsJson = configuration["Firebase:CredentialsJson"];
        var credentialsPath = configuration["Firebase:CredentialsPath"];
        FirebaseServiceAccount? serviceAccount = null;

        if (!string.IsNullOrWhiteSpace(credentialsJson))
        {
            serviceAccount = FirebaseServiceAccount.FromJson(credentialsJson);
        }
        else if (!string.IsNullOrWhiteSpace(credentialsPath))
        {
            serviceAccount = FirebaseServiceAccount.FromFile(credentialsPath.Trim());
        }

        if (serviceAccount is not null)
        {
            var projectIdOverride = configuration["Fcm:ProjectId"];
            var projectId = string.IsNullOrWhiteSpace(projectIdOverride)
                ? serviceAccount.ProjectId
                : projectIdOverride.Trim();

            services.AddSingleton(new FcmOptions(projectId));
            services.AddSingleton(serviceAccount);
            services.AddSingleton<IFcmAccessTokenProvider>(sp => new ServiceAccountFcmAccessTokenProvider(
                new HttpClient { Timeout = TimeSpan.FromSeconds(10) },
                sp.GetRequiredService<FirebaseServiceAccount>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ServiceAccountFcmAccessTokenProvider>>()));
            services.AddSingleton<IPushNotificationSender>(sp => new FcmHttpPushNotificationSender(
                new HttpClient { Timeout = TimeSpan.FromSeconds(10) },
                sp.GetRequiredService<FcmOptions>(),
                sp.GetRequiredService<IFcmAccessTokenProvider>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FcmHttpPushNotificationSender>>()));
            return;
        }

        var projectIdOnly = configuration["Fcm:ProjectId"];
        if (string.IsNullOrWhiteSpace(projectIdOnly))
        {
            services.AddSingleton<IPushNotificationSender, LoggingPushNotificationSender>();
            return;
        }

        var options = new FcmOptions(projectIdOnly.Trim(), configuration["Fcm:AccessToken"]);
        services.AddSingleton(options);
        services.AddSingleton<IFcmAccessTokenProvider, StaticFcmAccessTokenProvider>();
        services.AddSingleton<IPushNotificationSender>(sp => new FcmHttpPushNotificationSender(
            new HttpClient { Timeout = TimeSpan.FromSeconds(10) },
            sp.GetRequiredService<FcmOptions>(),
            sp.GetRequiredService<IFcmAccessTokenProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FcmHttpPushNotificationSender>>()));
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

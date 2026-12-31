using Azure.Communication.Email;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Common;
using Yuzuy.Application.Me.IdentityDeletions;
using Yuzuy.Infrastructure.Checks;
using Yuzuy.Infrastructure.Identity;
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
        services.AddScoped<ILimitLock, SqlLimitLock>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IAccessTokenRepository, AccessTokenRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IMonitorRepository, MonitorRepository>();
        services.AddScoped<IHeartbeatRepository, HeartbeatRepository>();
        services.AddScoped<ICheckStore, CheckStore>();
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IMonitorStatsRepository, MonitorStatsRepository>();
        services.AddScoped<IAlertRecipientRepository, AlertRecipientRepository>();
        services.AddScoped<IEmailOutbox, EmailOutbox>();
        services.AddScoped<IIdentityDeletionQueue, IdentityDeletionQueue>();

        services.AddSecretProtection(configuration);
        services.AddPushNotifications(configuration);
        services.AddAlertEmails(configuration);
        services.AddIdentityDirectory(configuration);
        services.AddSingleton<ICheckAddressPolicy, PublicAddressPolicy>();
        services.AddSingleton<ICheckRunner, SocketsHttpCheckRunner>();
        services.AddSingleton<SpainBlockList>();
        services.AddSingleton(sp => new SpainBlockFeed(
            new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
            {
                Timeout = TimeSpan.FromSeconds(15),
                MaxResponseContentBufferSize = SpainBlockFeed.MaxListBytes
            },
            sp.GetRequiredService<TimeProvider>()));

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
    /// Alert emails through ACS with Managed Identity when <c>Email:AcsEndpoint</c> is set; otherwise they
    /// are only logged, so local runs and tests never send mail.
    /// </summary>
    private static void AddAlertEmails(this IServiceCollection services, IConfiguration configuration)
    {
        var options = new EmailOptions();
        configuration.GetSection(EmailOptions.SectionName).Bind(options);
        services.AddSingleton(options);
        services.AddSingleton<IEmailUnsubscribeTokens, DataProtectionUnsubscribeTokens>();

        if (string.IsNullOrWhiteSpace(options.AcsEndpoint))
        {
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
            return;
        }

        var clientOptions = new EmailClientOptions();
        // The outbox owns retries and honours Retry-After itself; SDK retries would block the worker on a 429.
        clientOptions.Retry.MaxRetries = 0;
        // Keeps one slow send inside EmailOutboxProcessor.LeaseSafetyMargin.
        clientOptions.Retry.NetworkTimeout = TimeSpan.FromSeconds(30);
        services.AddSingleton(new EmailClient(new Uri(options.AcsEndpoint), new DefaultAzureCredential(), clientOptions));
        services.AddSingleton<IEmailSender, AcsEmailSender>();
    }

    /// <summary>
    /// Microsoft Graph for deleting Entra users, only when <c>Graph:TenantId</c>, <c>Graph:ClientId</c> and
    /// <c>Graph:ClientSecret</c> are all set. Otherwise nothing is registered and the queued deletions wait, so tests
    /// and machines without the secret never delete real users.
    /// </summary>
    private static void AddIdentityDirectory(this IServiceCollection services, IConfiguration configuration)
    {
        var tenantId = configuration["Graph:TenantId"];
        var clientId = configuration["Graph:ClientId"];
        var clientSecret = configuration["Graph:ClientSecret"];
        if (string.IsNullOrWhiteSpace(tenantId)
            || string.IsNullOrWhiteSpace(clientId)
            || string.IsNullOrWhiteSpace(clientSecret))
        {
            return;
        }

        var credential = new ClientSecretCredential(tenantId.Trim(), clientId.Trim(), clientSecret.Trim());
        services.AddSingleton<IIdentityDirectory>(new GraphIdentityDirectory(
            new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
            credential));
        // Registered only with a directory to call, so hosts without Graph still pass DI validation.
        services.AddScoped<IdentityDeletionProcessor>();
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

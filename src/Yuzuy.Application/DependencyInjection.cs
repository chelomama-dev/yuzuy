using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.AccessTokens;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Alerts.Channels;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Checks;
using Yuzuy.Application.Heartbeats;
using Yuzuy.Application.Incidents;
using Yuzuy.Application.Me;
using Yuzuy.Application.Monitors;
using Yuzuy.Application.Projects;
using Yuzuy.Application.Stats;
using Yuzuy.Application.Teams;

namespace Yuzuy.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<UserSyncService>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<UpdateMeHandler>();
        services.AddScoped<DeleteMeHandler>();
        services.AddScoped<RegisterDeviceHandler>();
        services.AddScoped<UnregisterDeviceHandler>();

        services.AddScoped<CreateTeamHandler>();
        services.AddScoped<GetTeamHandler>();
        services.AddScoped<RenameTeamHandler>();
        services.AddScoped<ChangeMemberRoleHandler>();
        services.AddScoped<RemoveMemberHandler>();

        services.AddScoped<ListInvitationsHandler>();
        services.AddScoped<CreateInvitationHandler>();
        services.AddScoped<CancelInvitationHandler>();
        services.AddScoped<AcceptInvitationHandler>();
        services.AddScoped<DeclineInvitationHandler>();

        services.AddScoped<TeamAccessService>();

        services.AddScoped<AccessTokenAuthenticator>();
        services.AddScoped<ListAccessTokensHandler>();
        services.AddScoped<CreateAccessTokenHandler>();
        services.AddScoped<RevokeAccessTokenHandler>();
        services.AddScoped<GetCurrentAccessTokenHandler>();

        services.AddScoped<ListProjectsHandler>();
        services.AddScoped<CreateProjectHandler>();
        services.AddScoped<RenameProjectHandler>();
        services.AddScoped<DeleteProjectHandler>();

        services.AddScoped<MonitorSecrets>();
        services.AddScoped<MonitorPresenter>();
        services.AddScoped<ListMonitorsHandler>();
        services.AddScoped<GetMonitorHandler>();
        services.AddScoped<CreateMonitorHandler>();
        services.AddScoped<UpdateMonitorHandler>();
        services.AddScoped<DeleteMonitorHandler>();

        services.AddScoped<HeartbeatPresenter>();
        services.AddScoped<ListHeartbeatsHandler>();
        services.AddScoped<GetHeartbeatHandler>();
        services.AddScoped<CreateHeartbeatHandler>();
        services.AddScoped<UpdateHeartbeatHandler>();
        services.AddScoped<RotatePingTokenHandler>();
        services.AddScoped<DeleteHeartbeatHandler>();
        services.AddScoped<ListHeartbeatEventsHandler>();
        services.AddScoped<PingHandler>();

        services.AddScoped<CheckExecutor>();
        services.AddScoped<CheckNowHandler>();
        services.AddScoped<ListChecksHandler>();

        services.AddScoped<ListIncidentsHandler>();
        services.AddScoped<GetIncidentHandler>();
        services.AddScoped<AcknowledgeIncidentHandler>();

        services.AddScoped<GetMonitorStatsHandler>();
        services.AddScoped<MonitorStatsRollupService>();

        services.AddScoped<IAlertDispatcher, AlertDispatcher>();
        services.AddScoped<UnsubscribeEmailAlertsHandler>();
        services.AddScoped<EmailAlertComposer>();
        services.AddScoped<EmailOutboxProcessor>();

        services.AddScoped<ChannelComposer>();
        services.AddScoped<ChannelOutboxProcessor>();
        services.AddScoped<ListAlertChannelsHandler>();
        services.AddScoped<CreateAlertChannelHandler>();
        services.AddScoped<DeleteAlertChannelHandler>();
        services.AddScoped<TestAlertChannelHandler>();

        return services;
    }
}

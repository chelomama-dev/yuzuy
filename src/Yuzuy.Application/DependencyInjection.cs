using Microsoft.Extensions.DependencyInjection;
using Yuzuy.Application.Me;
using Yuzuy.Application.Teams;

namespace Yuzuy.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<UserSyncService>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<UpdateMeHandler>();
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

        return services;
    }
}

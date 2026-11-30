using Microsoft.Extensions.DependencyInjection;

namespace Yuzuy.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        return services;
    }
}

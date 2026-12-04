using Microsoft.Extensions.DependencyInjection;

namespace LinkedInChat.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ISyncService, SyncService>();
        return services;
    }
}

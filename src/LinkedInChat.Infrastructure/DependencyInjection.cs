using LinkedInChat.Application;
using LinkedInChat.Infrastructure.Persistence;
using LinkedInChat.Infrastructure.Unipile;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LinkedInChat.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<UnipileOptions>(config.GetSection(UnipileOptions.Section));

        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(config.GetConnectionString("Default")));
        services.AddScoped<IChatStore, ChatStore>();
        services.AddScoped<IReportService, ReportService>();

        services.AddHttpClient<IUnipileClient, UnipileClient>().AddStandardResilienceHandler();
        return services;
    }
}

using LinkedInChat.Application.Conversations;
using LinkedInChat.Application.Reports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LinkedInChat.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the use cases. Hosts bind <see cref="ConversationOptions"/> and <see cref="ReportingOptions"/>
    /// (and the Worker binds <see cref="ProfileSyncOptions"/>) from configuration; the defaults apply otherwise.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ISyncService, SyncService>();
        services.AddScoped<IConversationService, ConversationService>();
        services.AddScoped<IActivityReportService, ActivityReportService>();
        return services;
    }
}

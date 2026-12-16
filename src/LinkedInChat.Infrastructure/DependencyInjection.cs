using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Infrastructure.AzureOpenAI;
using LinkedInChat.Infrastructure.Persistence;
using LinkedInChat.Infrastructure.Unipile;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace LinkedInChat.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<UnipileOptions>(config.GetSection(UnipileOptions.Section));
        services.Configure<AzureOpenAIOptions>(config.GetSection(AzureOpenAIOptions.Section));

        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(config.GetConnectionString("Default")));
        services.AddScoped<IChatStore, ChatStore>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IConversationReadStore, ConversationReadStore>();

        // Only GET is retried, so a sent message (POST) is never delivered twice. Attempts get 20 s so a slow send
        // is less likely to be cut off after Unipile has already delivered it.
        services.AddHttpClient<IUnipileClient, UnipileClient>()
            .AddStandardResilienceHandler(o =>
            {
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(20);
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(60);
                o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(60);
                o.Retry.ShouldHandle = args => ValueTask.FromResult(
                    args.Context.GetRequestMessage()?.Method == HttpMethod.Get
                    && HttpClientResiliencePredicates.IsTransient(args.Outcome));
            });

        // Model calls are slow: allow longer attempts. The circuit breaker window must be at least twice the attempt timeout.
        services.AddHttpClient<IChatSummarizer, AzureOpenAiChatSummarizer>()
            .AddStandardResilienceHandler(o =>
            {
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(60);
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(150);
                o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(150);
                o.Retry.MaxRetryAttempts = 1;
            });

        return services;
    }
}

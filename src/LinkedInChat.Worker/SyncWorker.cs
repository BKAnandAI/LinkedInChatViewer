using LinkedInChat.Application;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Worker;

public sealed class SyncOptions
{
    public int IntervalMinutes { get; set; } = 30;   // 30 to 60 minutes as agreed in the requirement document
}

public sealed class SyncWorker(IServiceScopeFactory scopes, IOptions<SyncOptions> options, ILogger<SyncWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes)));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var result = await scope.ServiceProvider.GetRequiredService<ISyncService>().RunAsync(stoppingToken);
                log.LogInformation("Sync finished: {Accounts} accounts, {New} new messages, {Failed} failed",
                    result.Accounts, result.NewMessages, result.FailedAccounts);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Sync run failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

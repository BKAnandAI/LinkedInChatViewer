using LinkedInChat.Application;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Worker;

public sealed class SyncOptions
{
    /// <summary>
    /// The chat UI reads only the database, so this is how stale a new customer message can be. Runs are incremental
    /// (they stop at the first chat older than the last sync), so a short interval is light on Unipile.
    /// </summary>
    public int IntervalMinutes { get; set; } = 5;
}

public sealed partial class SyncWorker(IServiceScopeFactory scopes, IOptions<SyncOptions> options, ILogger<SyncWorker> log) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Sync finished: {Accounts} accounts, {New} new messages, {Failed} failed")]
    private static partial void LogFinished(ILogger logger, int accounts, int @new, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sync run failed")]
    private static partial void LogRunFailed(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes)));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var result = await scope.ServiceProvider.GetRequiredService<ISyncService>().RunAsync(stoppingToken);
                LogFinished(log, result.Accounts, result.NewMessages, result.FailedAccounts);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogRunFailed(log, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

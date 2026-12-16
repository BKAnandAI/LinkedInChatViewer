using LinkedInChat.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Application;

/// <summary>
/// Copies chats, messages and customer profiles from Unipile into our database. The chat UI and the reports read
/// only the database, so this is the single way data gets in (apart from SyncChatAsync after a send).
/// Incremental: chats are read newest-first and paging stops once we reach chats older than the last
/// successful sync; messages are read newest-first and paging stops at the first page with nothing new.
/// </summary>
public sealed partial class SyncService(
    IUnipileClient unipile,
    IChatStore store,
    IOptions<ProfileSyncOptions> profileOptions,
    TimeProvider clock,
    ILogger<SyncService> log) : ISyncService
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Sync failed for account {AccountId}")]
    private static partial void LogAccountFailed(ILogger logger, Exception ex, string accountId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Profile lookup failed for customer {ProviderId}; retrying after the refresh period")]
    private static partial void LogProfileFailed(ILogger logger, Exception ex, string providerId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unipile returned the same cursor twice for chat {ChatId}; stopping")]
    private static partial void LogRepeatedCursor(ILogger logger, string chatId);

    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(5);
    private readonly ProfileSyncOptions _profiles = profileOptions.Value;

    public async Task<SyncResult> RunAsync(CancellationToken ct)
    {
        int newMessages = 0, failed = 0;
        var accounts = await unipile.GetLinkedInAccountsAsync(ct);

        foreach (var account in accounts)
        {
            var startedAt = clock.GetUtcNow();
            try
            {
                await store.UpsertAccountAsync(account.Id, account.Name, ct);
                newMessages += await SyncAccountAsync(account.Id, ct);
                await RefreshProfilesAsync(account.Id, ct);
                await store.MarkSyncedAsync(account.Id, startedAt, null, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                LogAccountFailed(log, ex, account.Id);
                await store.MarkSyncedAsync(account.Id, null, ex.Message, ct);
            }
        }

        return new SyncResult(accounts.Count, newMessages, failed);
    }

    public async Task<int> SyncChatAsync(string chatId, CancellationToken ct)
    {
        var (added, newest) = await SyncMessagesAsync(chatId, ct);
        if (newest is not null) await store.TouchChatAsync(chatId, newest.Value, ct);
        return added;
    }

    private async Task<int> SyncAccountAsync(string accountId, CancellationToken ct)
    {
        var total = 0;
        var lastSync = await store.GetLastSyncAsync(accountId, ct);
        string? cursor = null;
        var done = false;

        do
        {
            var page = await unipile.GetChatsAsync(accountId, cursor, ct);
            foreach (var chat in page.Items)
            {
                if (lastSync is not null && chat.Timestamp is not null && chat.Timestamp < lastSync - Overlap)
                {
                    done = true;   // chats are newest-first, everything after this is already synced
                    break;
                }

                var attendee = await unipile.GetChatAttendeeAsync(chat.Id, ct);
                var name = attendee?.Name ?? chat.Name ?? "Unknown contact";
                if (!string.IsNullOrEmpty(attendee?.ProviderId))
                    await store.UpsertCustomerBasicsAsync(attendee.ProviderId, name, attendee.PictureUrl, attendee.Headline, ct);

                await store.UpsertChatAsync(new Chat
                {
                    Id = chat.Id,
                    AccountId = accountId,
                    CustomerProviderId = attendee?.ProviderId,
                    CustomerName = name,
                    LastMessageAt = chat.Timestamp
                }, ct);

                total += (await SyncMessagesAsync(chat.Id, ct)).Added;
            }
            if (page.Cursor is not null && page.Cursor == cursor) break;
            cursor = page.Cursor;
        } while (cursor is not null && !done);

        return total;
    }

    private async Task<(int Added, DateTimeOffset? Newest)> SyncMessagesAsync(string chatId, CancellationToken ct)
    {
        var total = 0;
        DateTimeOffset? newest = null;
        string? cursor = null;
        do
        {
            var page = await unipile.GetMessagesAsync(chatId, cursor, ct);
            if (page.Items.Count > 0)
            {
                var pageNewest = page.Items.Max(m => m.Timestamp);
                if (newest is null || pageNewest > newest) newest = pageNewest;
            }

            var added = await store.AddMessagesAsync(page.Items.Select(m => new Message
            {
                Id = m.Id,
                ChatId = chatId,
                IsSender = m.IsSender,
                Text = m.Text,
                SentAt = m.Timestamp
            }).ToList(), ct);

            total += added;
            if (added == 0) break;   // nothing new on this page, older pages are already stored
            if (page.Cursor is not null && page.Cursor == cursor)
            {
                LogRepeatedCursor(log, chatId);
                break;
            }
            cursor = page.Cursor;
        } while (cursor is not null);
        return (total, newest);
    }

    /// <summary>
    /// Fetches full profiles (photo, title, company) for this account's customers, within the daily and per-run caps.
    /// Customers seen before this feature existed are picked up here too, a few per run.
    /// </summary>
    private async Task RefreshProfilesAsync(string accountId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var usedToday = await store.CountProfileLookupsSinceAsync(accountId, now.AddDays(-1), ct);
        var budget = Math.Min(_profiles.MaxLookupsPerRun, _profiles.MaxLookupsPerAccountPerDay - usedToday);
        if (budget <= 0) return;

        var due = await store.GetCustomersToRefreshAsync(accountId, now.AddDays(-Math.Max(1, _profiles.RefreshAfterDays)), budget, ct);
        foreach (var customer in due)
        {
            UnipileUserProfile? profile = null;
            try
            {
                profile = await unipile.GetUserProfileAsync(accountId, customer.ProviderId, ct);
            }
            catch (HttpRequestException ex)
            {
                LogProfileFailed(log, ex, customer.ProviderId);   // the lookup still counts against the quota
            }
            await store.SaveCustomerProfileAsync(customer.ProviderId, customer.FallbackName, accountId, profile, clock.GetUtcNow(), ct);
        }
    }
}

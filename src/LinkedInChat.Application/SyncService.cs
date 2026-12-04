using LinkedInChat.Domain;
using Microsoft.Extensions.Logging;

namespace LinkedInChat.Application;

/// <summary>
/// Copies chats and messages from Unipile into our database.
/// Incremental: chats are read newest-first and paging stops once we reach chats older than the last
/// successful sync; messages are read newest-first and paging stops at the first page with nothing new.
/// </summary>
public sealed class SyncService(IUnipileClient unipile, IChatStore store, ILogger<SyncService> log) : ISyncService
{
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(5);

    public async Task<SyncResult> RunAsync(CancellationToken ct)
    {
        int newMessages = 0, failed = 0;
        var accounts = await unipile.GetLinkedInAccountsAsync(ct);

        foreach (var account in accounts)
        {
            var startedAt = DateTimeOffset.UtcNow;
            try
            {
                await store.UpsertAccountAsync(account.Id, account.Name, ct);
                newMessages += await SyncAccountAsync(account.Id, ct);
                await store.MarkSyncedAsync(account.Id, startedAt, null, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                log.LogError(ex, "Sync failed for account {AccountId}", account.Id);
                await store.MarkSyncedAsync(account.Id, null, ex.Message, ct);
            }
        }

        return new SyncResult(accounts.Count, newMessages, failed);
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

                var customer = await unipile.GetCustomerAsync(chat.Id, ct);
                await store.UpsertChatAsync(new Chat
                {
                    Id = chat.Id,
                    AccountId = accountId,
                    CustomerProviderId = customer.ProviderId,
                    CustomerName = customer.Name,
                    LastMessageAt = chat.Timestamp
                }, ct);

                total += await SyncMessagesAsync(chat.Id, ct);
            }
            cursor = page.Cursor;
        } while (cursor is not null && !done);

        return total;
    }

    private async Task<int> SyncMessagesAsync(string chatId, CancellationToken ct)
    {
        var total = 0;
        string? cursor = null;
        do
        {
            var page = await unipile.GetMessagesAsync(chatId, cursor, ct);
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
            cursor = page.Cursor;
        } while (cursor is not null);
        return total;
    }
}

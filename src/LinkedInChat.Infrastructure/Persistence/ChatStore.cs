using LinkedInChat.Application;
using LinkedInChat.Domain;
using Microsoft.EntityFrameworkCore;

namespace LinkedInChat.Infrastructure.Persistence;

public sealed class ChatStore(AppDbContext db) : IChatStore
{
    public async Task UpsertAccountAsync(string id, string name, CancellationToken ct)
    {
        var account = await db.Accounts.FindAsync([id], ct);
        if (account is null) db.Accounts.Add(new LinkedInAccount { Id = id, DisplayName = name });
        else account.DisplayName = name;
        await db.SaveChangesAsync(ct);
    }

    public Task<DateTimeOffset?> GetLastSyncAsync(string accountId, CancellationToken ct) =>
        db.Accounts.Where(a => a.Id == accountId).Select(a => a.LastSyncAt).FirstOrDefaultAsync(ct);

    public async Task UpsertChatAsync(Chat chat, CancellationToken ct)
    {
        var existing = await db.Chats.FindAsync([chat.Id], ct);
        if (existing is null) db.Chats.Add(chat);
        else
        {
            existing.CustomerName = chat.CustomerName;
            existing.CustomerProviderId = chat.CustomerProviderId;
            existing.LastMessageAt = chat.LastMessageAt;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> AddMessagesAsync(IReadOnlyCollection<Message> messages, CancellationToken ct)
    {
        if (messages.Count == 0) return 0;
        var ids = messages.Select(m => m.Id).ToList();
        var known = (await db.Messages.Where(m => ids.Contains(m.Id)).Select(m => m.Id).ToListAsync(ct)).ToHashSet();
        var fresh = messages.Where(m => !known.Contains(m.Id)).DistinctBy(m => m.Id).ToList();
        db.Messages.AddRange(fresh);
        await db.SaveChangesAsync(ct);
        return fresh.Count;
    }

    public async Task MarkSyncedAsync(string accountId, DateTimeOffset? syncedAt, string? error, CancellationToken ct)
    {
        var account = await db.Accounts.FindAsync([accountId], ct);
        if (account is null) return;
        if (syncedAt is not null) account.LastSyncAt = syncedAt;
        account.LastError = error;
        await db.SaveChangesAsync(ct);
    }
}

using LinkedInChat.Application;
using LinkedInChat.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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
            existing.CustomerProviderId = chat.CustomerProviderId ?? existing.CustomerProviderId;
            if (existing.LastMessageAt is null || chat.LastMessageAt > existing.LastMessageAt)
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
        if (fresh.Count == 0) return 0;

        db.Messages.AddRange(fresh);
        try
        {
            await db.SaveChangesAsync(ct);
            return fresh.Count;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another writer (the Worker, or the Web app after a send) stored some of these meanwhile.
            // Fall back to row-by-row inserts that skip duplicates.
            foreach (var m in fresh) db.Entry(m).State = EntityState.Detached;
            var added = 0;
            foreach (var m in fresh)
            {
                added += await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""INSERT INTO "Messages" ("Id", "ChatId", "IsSender", "Text", "SentAt") VALUES ({m.Id}, {m.ChatId}, {m.IsSender}, {m.Text}, {m.SentAt}) ON CONFLICT ("Id") DO NOTHING""",
                    ct);
            }
            return added;
        }
    }

    public async Task MarkSyncedAsync(string accountId, DateTimeOffset? syncedAt, string? errorMessage, CancellationToken ct)
    {
        var account = await db.Accounts.FindAsync([accountId], ct);
        if (account is null) return;
        if (syncedAt is not null) account.LastSyncAt = syncedAt;
        account.LastError = errorMessage;
        await db.SaveChangesAsync(ct);
    }

    public Task TouchChatAsync(string chatId, DateTimeOffset at, CancellationToken ct) =>
        db.Chats
            .Where(c => c.Id == chatId && (c.LastMessageAt == null || c.LastMessageAt < at))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastMessageAt, at), ct);

    public async Task UpsertCustomerBasicsAsync(string providerId, string name, string? pictureUrl, string? headline, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([providerId], ct);
        if (customer is null)
        {
            db.Customers.Add(new Customer { ProviderId = providerId, Name = name, PictureUrl = pictureUrl, Headline = headline });
        }
        else
        {
            customer.Name = name;
            customer.PictureUrl = pictureUrl ?? customer.PictureUrl;
            customer.Headline = headline ?? customer.Headline;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerToRefresh>> GetCustomersToRefreshAsync(
        string accountId, DateTimeOffset staleBefore, int limit, CancellationToken ct)
    {
        if (limit <= 0) return [];
        var rows = await (
            from c in db.Chats.AsNoTracking()
            where c.AccountId == accountId && c.CustomerProviderId != null
            join cu in db.Customers.AsNoTracking() on c.CustomerProviderId equals cu.ProviderId into joined
            from cu in joined.DefaultIfEmpty()
            where cu == null || cu.ProfileSyncedAt == null || cu.ProfileSyncedAt < staleBefore
            group new { c.CustomerName, c.LastMessageAt, Synced = cu == null ? null : cu.ProfileSyncedAt }
                by c.CustomerProviderId into g
            select new
            {
                ProviderId = g.Key!,
                Name = g.Max(x => x.CustomerName),
                Synced = g.Max(x => x.Synced),
                Recent = g.Max(x => x.LastMessageAt)
            })
            // Never-fetched first, then the oldest lookups; among equals, customers with recent activity first.
            .OrderBy(x => x.Synced != null)
            .ThenBy(x => x.Synced)
            .ThenByDescending(x => x.Recent)
            .Take(limit)
            .ToListAsync(ct);

        return rows.Select(r => new CustomerToRefresh(r.ProviderId, r.Name ?? "Unknown contact")).ToList();
    }

    public Task<int> CountProfileLookupsSinceAsync(string accountId, DateTimeOffset since, CancellationToken ct) =>
        db.Customers.CountAsync(c => c.ProfileAccountId == accountId && c.ProfileSyncedAt >= since, ct);

    public async Task SaveCustomerProfileAsync(string providerId, string fallbackName, string accountId, UnipileUserProfile? profile,
        DateTimeOffset lookedUpAt, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([providerId], ct);
        if (customer is null)
        {
            customer = new Customer { ProviderId = providerId, Name = fallbackName };
            db.Customers.Add(customer);
        }

        if (profile is not null)
        {
            customer.Name = profile.Name ?? customer.Name;
            customer.PictureUrl = profile.PictureUrl ?? customer.PictureUrl;
            customer.Headline = profile.Headline ?? customer.Headline;
            customer.Position = profile.CurrentPosition;
            customer.Company = profile.CurrentCompany;
        }
        customer.ProfileSyncedAt = lookedUpAt;
        customer.ProfileAccountId = accountId;
        await db.SaveChangesAsync(ct);
    }
}

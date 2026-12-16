using LinkedInChat.Application.Conversations;
using Microsoft.EntityFrameworkCore;

// string.Compare inside these queries is translated to SQL "Id > @id" and never runs in .NET. It must use the same
// database collation as the ORDER BY on Id, so the keyset stays consistent; an ordinal overload would not translate.
#pragma warning disable CA1309

namespace LinkedInChat.Infrastructure.Persistence;

/// <summary>
/// The chat UI's view of the synced data. Read-only, no tracking. Lists use keyset paging (time, id), so new rows
/// arriving from the sync never shift or repeat a page.
/// </summary>
public sealed class ConversationReadStore(AppDbContext db) : IConversationReadStore
{
    public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct) =>
        await db.Accounts.AsNoTracking()
            .Select(a => new AccountDto(a.Id, a.DisplayName, a.LastSyncAt, a.LastError))
            .ToListAsync(ct);

    public async Task<StorePage<ChatListItemDto>> GetChatsAsync(
        string accountId, string? keyword, string? search, ListPosition? after, int pageSize, CancellationToken ct)
    {
        var chats = db.Chats.AsNoTracking().Where(c => c.AccountId == accountId);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var pattern = Like(keyword);
            chats = chats.Where(c => db.Messages.Any(m => m.ChatId == c.Id && m.Text != null && EF.Functions.ILike(m.Text, pattern, "\\")));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = Like(search);
            chats = chats.Where(c => EF.Functions.ILike(c.CustomerName, pattern, "\\"));
        }

        // Order: chats with a time, newest first; then chats without a time. Ties broken by id.
        if (after is { At: not null })
        {
            var at = after.At.Value;
            chats = chats.Where(c =>
                c.LastMessageAt < at
                || (c.LastMessageAt == at && string.Compare(c.Id, after.Id) > 0)
                || c.LastMessageAt == null);
        }
        else if (after is not null)
        {
            chats = chats.Where(c => c.LastMessageAt == null && string.Compare(c.Id, after.Id) > 0);
        }

        var rows = await (
            from c in chats
            join cu in db.Customers.AsNoTracking() on c.CustomerProviderId equals cu.ProviderId into joined
            from cu in joined.DefaultIfEmpty()
            orderby c.LastMessageAt == null, c.LastMessageAt descending, c.Id
            select new ChatListItemDto(
                c.Id,
                c.AccountId,
                c.CustomerName,
                cu == null ? null : cu.PictureUrl,
                cu == null ? null : cu.Headline ?? cu.Position,
                c.LastMessageAt))
            .Take(pageSize + 1)
            .ToListAsync(ct);

        return Page(rows, pageSize, r => new ListPosition(r.LastMessageAt, r.Id));
    }

    public async Task<CustomerProfileDto?> GetCustomerAsync(string accountId, string chatId, CancellationToken ct) =>
        await (
            from c in db.Chats.AsNoTracking()
            where c.Id == chatId && c.AccountId == accountId
            join cu in db.Customers.AsNoTracking() on c.CustomerProviderId equals cu.ProviderId into joined
            from cu in joined.DefaultIfEmpty()
            select new CustomerProfileDto(
                c.Id,
                c.CustomerProviderId,
                cu == null ? c.CustomerName : cu.Name,
                cu == null ? null : cu.PictureUrl,
                cu == null ? null : cu.Position,
                cu == null ? null : cu.Company,
                cu == null ? null : cu.Headline))
            .FirstOrDefaultAsync(ct);

    public Task<bool> ChatExistsAsync(string chatId, CancellationToken ct) =>
        db.Chats.AsNoTracking().AnyAsync(c => c.Id == chatId, ct);

    public async Task<StorePage<MessageDto>> GetMessagesAsync(string chatId, ListPosition? after, int pageSize, CancellationToken ct)
    {
        var messages = db.Messages.AsNoTracking().Where(m => m.ChatId == chatId);
        if (after is not null)
        {
            // Message times are never null, so a position without a time cannot come from this list.
            var at = after.At ?? throw new InvalidRequestException("cursor is not valid.");
            messages = messages.Where(m => m.SentAt < at || (m.SentAt == at && string.Compare(m.Id, after.Id) > 0));
        }

        var rows = await messages
            .OrderByDescending(m => m.SentAt).ThenBy(m => m.Id)
            .Select(m => new MessageDto(m.Id, m.IsSender, m.Text, m.SentAt))
            .Take(pageSize + 1)
            .ToListAsync(ct);

        return Page(rows, pageSize, r => new ListPosition(r.SentAt, r.Id));
    }

    /// <summary>Reads one row more than the page, so we know whether another page exists without a COUNT.</summary>
    private static StorePage<T> Page<T>(List<T> rows, int pageSize, Func<T, ListPosition> positionOf)
    {
        if (rows.Count <= pageSize) return new StorePage<T>(rows, null);
        var items = rows.Take(pageSize).ToList();
        return new StorePage<T>(items, positionOf(items[^1]));
    }

    private static string Like(string text) => "%" + ReportService.EscapeLike(text.Trim()) + "%";
}

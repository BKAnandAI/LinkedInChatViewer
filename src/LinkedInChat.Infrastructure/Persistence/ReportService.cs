using LinkedInChat.Application;
using LinkedInChat.Domain;
using Microsoft.EntityFrameworkCore;

namespace LinkedInChat.Infrastructure.Persistence;

/// <summary>
/// Sample implementation: loads the period's messages and applies ChatMetrics in memory.
/// Move to SQL or a summary table when volume grows (see docs/architecture/database-design.md).
/// </summary>
public sealed class ReportService(AppDbContext db) : IReportService
{
    public async Task<IReadOnlyList<EmployeeSummaryDto>> GetEmployeeSummariesAsync(
        DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct)
    {
        var rows = await (
            from m in db.Messages
            join c in db.Chats on m.ChatId equals c.Id
            join a in db.Accounts on c.AccountId equals a.Id
            where m.SentAt >= periodStart && m.SentAt < periodEnd
            select new { a.Id, a.DisplayName, Message = m })
            .AsNoTracking()
            .ToListAsync(ct);

        return rows
            .GroupBy(r => new { r.Id, r.DisplayName })
            .Select(g => new EmployeeSummaryDto(g.Key.DisplayName, ChatMetrics.Summarize(g.Select(x => x.Message))))
            .OrderBy(x => x.Employee)
            .ToList();
    }

    public async Task<IReadOnlyList<MessageStamp>> GetMessageStampsAsync(
        DateTimeOffset periodStart, DateTimeOffset periodEnd, string? accountId, string? chatKeyword, CancellationToken ct)
    {
        var query =
            from m in db.Messages
            join c in db.Chats on m.ChatId equals c.Id
            where m.SentAt >= periodStart && m.SentAt < periodEnd
            select new { m.ChatId, m.SentAt, m.IsSender, c.AccountId };

        if (accountId is not null) query = query.Where(x => x.AccountId == accountId);

        if (!string.IsNullOrWhiteSpace(chatKeyword))
        {
            var pattern = "%" + EscapeLike(chatKeyword.Trim()) + "%";
            query = query.Where(x => db.Messages.Any(k =>
                k.ChatId == x.ChatId && k.Text != null && EF.Functions.ILike(k.Text, pattern, "\\")));
        }

        var rows = await query.AsNoTracking().Select(x => new { x.SentAt, x.IsSender }).ToListAsync(ct);
        return rows.Select(r => new MessageStamp(r.SentAt, r.IsSender)).ToList();
    }

    internal static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal);
}

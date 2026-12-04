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
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var rows = await (
            from m in db.Messages
            join c in db.Chats on m.ChatId equals c.Id
            join a in db.Accounts on c.AccountId equals a.Id
            where m.SentAt >= @from && m.SentAt < to
            select new { a.Id, a.DisplayName, Message = m })
            .AsNoTracking()
            .ToListAsync(ct);

        return rows
            .GroupBy(r => new { r.Id, r.DisplayName })
            .Select(g => new EmployeeSummaryDto(g.Key.DisplayName, ChatMetrics.Summarize(g.Select(x => x.Message))))
            .OrderBy(x => x.Employee)
            .ToList();
    }
}

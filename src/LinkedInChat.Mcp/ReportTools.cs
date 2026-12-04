using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using LinkedInChat.Application;
using ModelContextProtocol.Server;

namespace LinkedInChat.Mcp;

/// <summary>
/// Read-only tools for Claude. Run this process with the report_ro database login so it can never change data.
/// Add one tool per management question; never expose free-form SQL.
/// </summary>
[McpServerToolType]
public static class ReportTools
{
    [McpServerTool(Name = "get_employee_summary"),
     Description("Messages sent, messages received, customers contacted, customers who replied and response rate per employee for a date range.")]
    public static async Task<string> GetEmployeeSummary(
        IReportService reports,
        [Description("Start date, yyyy-MM-dd")] string from,
        [Description("End date, yyyy-MM-dd (inclusive)")] string to,
        [Description("Optional employee name to filter on")] string? employee = null,
        CancellationToken ct = default)
    {
        var start = DateTimeOffset.ParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        var end = DateTimeOffset.ParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).AddDays(1);

        var items = await reports.GetEmployeeSummariesAsync(start, end, ct);
        if (!string.IsNullOrWhiteSpace(employee))
            items = items.Where(i => i.Employee.Contains(employee, StringComparison.OrdinalIgnoreCase)).ToList();

        return JsonSerializer.Serialize(new { from, to, items });
    }
}

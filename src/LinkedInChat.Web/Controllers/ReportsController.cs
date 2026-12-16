using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Application.Reports;
using LinkedInChat.Domain;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInChat.Web.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(IReportService reports, IActivityReportService activity) : ControllerBase
{
    /// <summary>Sent, received, contacted, responded and response rate per employee. Defaults to the current month (UTC).</summary>
    [HttpGet("employee-summary")]
    public async Task<IActionResult> EmployeeSummary([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var start = from ?? new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var end = to ?? start.AddMonths(1);
        return Ok(new { from = start, to = end, items = await reports.GetEmployeeSummariesAsync(start, end, ct) });
    }

    /// <summary>
    /// Sent and received message counts per day, week or month over synced messages (POC-08).
    /// Dates are inclusive and in the reporting time zone. Example: ?from=2026-12-01&amp;to=2026-12-31&amp;granularity=week
    /// </summary>
    [HttpGet("activity")]
    [ServiceFilter(typeof(LinkedInChat.Web.Infrastructure.ChatUiEnabledFilter))]   // no sign-in yet (G-02): off unless ChatUi:Enabled
    public async Task<ActionResult<ActivityReportDto>> Activity(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? granularity,
        [FromQuery] string? accountId, [FromQuery] bool keywordOnly, CancellationToken ct)
    {
        if (from is null || to is null) throw new InvalidRequestException("'from' and 'to' are required (yyyy-MM-dd).");
        if (!Enum.TryParse<ActivityGranularity>(granularity ?? "day", ignoreCase: true, out var g) || !Enum.IsDefined(g))
            throw new InvalidRequestException("granularity must be day, week or month.");

        return await activity.GetAsync(new ActivityReportRequest(from.Value, to.Value, g, accountId, keywordOnly), ct);
    }
}

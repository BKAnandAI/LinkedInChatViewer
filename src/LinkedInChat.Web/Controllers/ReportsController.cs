using LinkedInChat.Application;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInChat.Web.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(IReportService reports) : ControllerBase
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
}

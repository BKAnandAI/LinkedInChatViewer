using LinkedInChat.Application.Conversations;
using LinkedInChat.Domain;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Application.Reports;

public sealed class ReportingOptions
{
    public const string Section = "Reporting";

    /// <summary>IANA or Windows time zone id that defines day, week and month boundaries (metric-definitions.md).</summary>
    public string TimeZone { get; set; } = "Asia/Kolkata";

    /// <summary>Longest range one report may cover, in days.</summary>
    public int MaxRangeDays { get; set; } = 731;
}

/// <param name="FromDate">First day, inclusive, in the reporting time zone.</param>
/// <param name="ToDate">Last day, inclusive, in the reporting time zone.</param>
/// <param name="KeywordChatsOnly">Count only chats that contain the configured keyword (POC-02).</param>
public sealed record ActivityReportRequest(
    DateOnly FromDate, DateOnly ToDate, ActivityGranularity Granularity, string? AccountId, bool KeywordChatsOnly);

public sealed record ActivityTotalsDto(int Sent, int Received, int Total);

public sealed record ActivityReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    ActivityGranularity Granularity,
    string TimeZone,
    string? AccountId,
    string? Keyword,
    ActivityTotalsDto Totals,
    IReadOnlyList<ActivityBucket> Buckets);

public interface IActivityReportService
{
    Task<ActivityReportDto> GetAsync(ActivityReportRequest request, CancellationToken ct);
}

/// <summary>
/// Message analytics (POC-08): sent and received counts per day, week or month over stored (synced) messages.
/// </summary>
public sealed class ActivityReportService(
    IReportService reports,
    IOptions<ReportingOptions> reporting,
    IOptions<ConversationOptions> conversations) : IActivityReportService
{
    public async Task<ActivityReportDto> GetAsync(ActivityReportRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ToDate < request.FromDate)
            throw new InvalidRequestException("'to' must be on or after 'from'.");
        var days = request.ToDate.DayNumber - request.FromDate.DayNumber + 1;
        if (days > reporting.Value.MaxRangeDays)
            throw new InvalidRequestException($"The range may cover at most {reporting.Value.MaxRangeDays} days.");
        if (!Enum.IsDefined(request.Granularity))
            throw new InvalidRequestException("Granularity must be day, week or month.");

        var zone = ResolveZone(reporting.Value.TimeZone);
        var (start, end) = MessageActivity.ToUtcRange(request.FromDate, request.ToDate, zone);
        var keyword = request.KeywordChatsOnly && !string.IsNullOrWhiteSpace(conversations.Value.Keyword)
            ? conversations.Value.Keyword.Trim()
            : null;
        var accountId = string.IsNullOrWhiteSpace(request.AccountId) ? null : request.AccountId;

        var stamps = await reports.GetMessageStampsAsync(start, end, accountId, keyword, ct);
        var buckets = MessageActivity.Group(stamps, zone, request.Granularity, request.FromDate, request.ToDate);
        var sent = buckets.Sum(b => b.Sent);
        var received = buckets.Sum(b => b.Received);

        return new ActivityReportDto(
            request.FromDate, request.ToDate, request.Granularity, zone.Id, accountId, keyword,
            new ActivityTotalsDto(sent, received, sent + received), buckets);
    }

    private static TimeZoneInfo ResolveZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException ex)
        {
            throw new FeatureNotConfiguredException($"Reporting time zone '{id}' is not known on this server.", ex);
        }
    }
}

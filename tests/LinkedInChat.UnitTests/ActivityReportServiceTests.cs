using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Application.Reports;
using LinkedInChat.Domain;
using Microsoft.Extensions.Options;

namespace LinkedInChat.UnitTests;

public class ActivityReportServiceTests
{
    private sealed class FakeReports : IReportService
    {
        public (DateTimeOffset Start, DateTimeOffset End, string? AccountId, string? Keyword)? Query { get; private set; }
        public List<MessageStamp> Stamps { get; } = [];

        public Task<IReadOnlyList<EmployeeSummaryDto>> GetEmployeeSummariesAsync(DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MessageStamp>> GetMessageStampsAsync(
            DateTimeOffset periodStart, DateTimeOffset periodEnd, string? accountId, string? chatKeyword, CancellationToken ct)
        {
            Query = (periodStart, periodEnd, accountId, chatKeyword);
            return Task.FromResult<IReadOnlyList<MessageStamp>>(Stamps);
        }
    }

    private static ActivityReportService Create(FakeReports reports, int maxDays = 731) =>
        new(reports,
            Options.Create(new ReportingOptions { TimeZone = "Asia/Kolkata", MaxRangeDays = maxDays }),
            Options.Create(new ConversationOptions { Keyword = "Procurekey" }));

    [Fact]
    public async Task Totals_and_buckets_come_from_stored_messages_in_the_reporting_zone()
    {
        var reports = new FakeReports();
        reports.Stamps.Add(new MessageStamp(new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero), true));
        reports.Stamps.Add(new MessageStamp(new DateTimeOffset(2026, 12, 2, 4, 0, 0, TimeSpan.Zero), false));
        reports.Stamps.Add(new MessageStamp(new DateTimeOffset(2026, 12, 2, 5, 0, 0, TimeSpan.Zero), false));

        var r = await Create(reports).GetAsync(
            new ActivityReportRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), ActivityGranularity.Day, null, false), default);

        Assert.Equal(new ActivityTotalsDto(1, 2, 3), r.Totals);
        Assert.Equal(2, r.Buckets.Count);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 18, 30, 0, TimeSpan.Zero), reports.Query!.Value.Start);
        Assert.Null(reports.Query!.Value.Keyword);
        Assert.Null(r.Keyword);
    }

    [Fact]
    public async Task Keyword_and_account_are_passed_to_the_query()
    {
        var reports = new FakeReports();
        var r = await Create(reports).GetAsync(
            new ActivityReportRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), ActivityGranularity.Day, "acc1", true), default);

        Assert.Equal(("acc1", "Procurekey"), (reports.Query!.Value.AccountId, reports.Query!.Value.Keyword));
        Assert.Equal("Procurekey", r.Keyword);
    }

    [Fact]
    public async Task To_before_from_is_rejected() =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => Create(new FakeReports()).GetAsync(
            new ActivityReportRequest(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1), ActivityGranularity.Day, null, false), default));

    [Fact]
    public async Task Range_longer_than_the_limit_is_rejected() =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => Create(new FakeReports(), maxDays: 31).GetAsync(
            new ActivityReportRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), ActivityGranularity.Day, null, false), default));

    [Fact]
    public async Task Unknown_time_zone_is_reported_as_configuration_problem()
    {
        var service = new ActivityReportService(new FakeReports(),
            Options.Create(new ReportingOptions { TimeZone = "Mars/Olympus" }), Options.Create(new ConversationOptions()));

        await Assert.ThrowsAsync<FeatureNotConfiguredException>(() => service.GetAsync(
            new ActivityReportRequest(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), ActivityGranularity.Day, null, false), default));
    }
}

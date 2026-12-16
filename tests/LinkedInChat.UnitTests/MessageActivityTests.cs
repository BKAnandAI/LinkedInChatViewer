using LinkedInChat.Domain;

namespace LinkedInChat.UnitTests;

public class MessageActivityTests
{
    private static readonly TimeZoneInfo Ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    private static DateTimeOffset Utc(int y, int m, int d, int h = 0, int min = 0) => new(y, m, d, h, min, 0, TimeSpan.Zero);

    [Fact]
    public void Utc_range_covers_whole_local_days()
    {
        var (start, end) = MessageActivity.ToUtcRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Ist);

        Assert.Equal(Utc(2026, 11, 30, 18, 30), start);   // 1 Dec 00:00 IST
        Assert.Equal(Utc(2026, 12, 31, 18, 30), end);     // 1 Jan 00:00 IST, exclusive
    }

    [Fact]
    public void Message_late_in_the_UTC_day_counts_on_the_next_IST_day()
    {
        var stamps = new[] { new MessageStamp(Utc(2026, 12, 1, 20, 0), IsSender: true) };   // 2 Dec 01:30 IST

        var buckets = MessageActivity.Group(stamps, Ist, ActivityGranularity.Day, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));

        Assert.Equal(2, buckets.Count);
        Assert.Equal(0, buckets[0].Total);
        Assert.Equal(new ActivityBucket(new DateOnly(2026, 12, 2), 1, 0), buckets[1]);
    }

    [Fact]
    public void Day_buckets_include_empty_days_and_split_sent_and_received()
    {
        var stamps = new[]
        {
            new MessageStamp(Utc(2026, 12, 1, 5), true),
            new MessageStamp(Utc(2026, 12, 1, 6), false),
            new MessageStamp(Utc(2026, 12, 3, 6), false)
        };

        var buckets = MessageActivity.Group(stamps, Ist, ActivityGranularity.Day, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3));

        Assert.Equal(
            [
                new ActivityBucket(new DateOnly(2026, 12, 1), 1, 1),
                new ActivityBucket(new DateOnly(2026, 12, 2), 0, 0),
                new ActivityBucket(new DateOnly(2026, 12, 3), 0, 1)
            ],
            buckets);
    }

    [Fact]
    public void Weeks_start_on_Monday()
    {
        // 2026-12-06 is a Sunday, 2026-12-07 a Monday.
        Assert.Equal(new DateOnly(2026, 11, 30), MessageActivity.PeriodStartOf(new DateOnly(2026, 12, 6), ActivityGranularity.Week));
        Assert.Equal(new DateOnly(2026, 12, 7), MessageActivity.PeriodStartOf(new DateOnly(2026, 12, 7), ActivityGranularity.Week));

        var stamps = new[]
        {
            new MessageStamp(Utc(2026, 12, 6, 6), true),    // Sunday
            new MessageStamp(Utc(2026, 12, 7, 6), false)    // Monday
        };
        var buckets = MessageActivity.Group(stamps, Ist, ActivityGranularity.Week, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13));

        Assert.Equal(
            [new ActivityBucket(new DateOnly(2026, 11, 30), 1, 0), new ActivityBucket(new DateOnly(2026, 12, 7), 0, 1)],
            buckets);
    }

    [Fact]
    public void Month_buckets_and_messages_outside_the_range_are_ignored()
    {
        var stamps = new[]
        {
            new MessageStamp(Utc(2026, 10, 31, 12), true),   // before range
            new MessageStamp(Utc(2026, 11, 15, 12), true),
            new MessageStamp(Utc(2026, 12, 15, 12), false),
            new MessageStamp(Utc(2027, 1, 1, 12), false)     // after range
        };

        var buckets = MessageActivity.Group(stamps, Ist, ActivityGranularity.Month, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(
            [new ActivityBucket(new DateOnly(2026, 11, 1), 1, 0), new ActivityBucket(new DateOnly(2026, 12, 1), 0, 1)],
            buckets);
    }

    [Fact]
    public void Last_day_before_first_day_is_rejected() =>
        Assert.Throws<ArgumentException>(() =>
            MessageActivity.Group([], Ist, ActivityGranularity.Day, new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1)));
}

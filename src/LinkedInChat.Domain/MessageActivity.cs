namespace LinkedInChat.Domain;

public enum ActivityGranularity
{
    Day,
    Week,
    Month
}

/// <summary>When a message was sent and in which direction. IsSender is true when the employee sent it.</summary>
public sealed record MessageStamp(DateTimeOffset SentAt, bool IsSender);

/// <summary>Sent and received counts for one day, week (starting Monday) or month, in the reporting time zone.</summary>
public sealed record ActivityBucket(DateOnly PeriodStart, int Sent, int Received)
{
    public int Total => Sent + Received;
}

/// <summary>
/// Groups messages into day, week or month buckets in the reporting time zone (docs/requirements/metric-definitions.md).
/// Pure logic, no I/O.
/// </summary>
public static class MessageActivity
{
    /// <summary>First instant of <paramref name="firstDay"/> and first instant after <paramref name="lastDay"/>, both in UTC.</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) ToUtcRange(DateOnly firstDay, DateOnly lastDay, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return (StartOfDayUtc(firstDay, zone), StartOfDayUtc(lastDay.AddDays(1), zone));
    }

    public static DateOnly PeriodStartOf(DateOnly day, ActivityGranularity granularity) => granularity switch
    {
        ActivityGranularity.Day => day,
        ActivityGranularity.Week => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),   // ISO weeks start on Monday
        ActivityGranularity.Month => new DateOnly(day.Year, day.Month, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(granularity))
    };

    /// <summary>
    /// One bucket per period from the period containing <paramref name="firstDay"/> to the one containing
    /// <paramref name="lastDay"/>, including empty periods so charts and tables have no gaps.
    /// Messages outside the days are ignored.
    /// </summary>
    public static IReadOnlyList<ActivityBucket> Group(
        IEnumerable<MessageStamp> messages, TimeZoneInfo zone, ActivityGranularity granularity, DateOnly firstDay, DateOnly lastDay)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(zone);
        if (lastDay < firstDay) throw new ArgumentException("lastDay is before firstDay.", nameof(lastDay));

        var counts = new SortedDictionary<DateOnly, (int Sent, int Received)>();
        for (var p = PeriodStartOf(firstDay, granularity); p <= lastDay; p = Next(p, granularity))
            counts[p] = (0, 0);

        foreach (var m in messages)
        {
            var localDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(m.SentAt, zone).DateTime);
            if (localDay < firstDay || localDay > lastDay) continue;

            var key = PeriodStartOf(localDay, granularity);
            var (sent, received) = counts[key];
            counts[key] = m.IsSender ? (sent + 1, received) : (sent, received + 1);
        }

        return counts.Select(kv => new ActivityBucket(kv.Key, kv.Value.Sent, kv.Value.Received)).ToList();
    }

    private static DateOnly Next(DateOnly periodStart, ActivityGranularity granularity) => granularity switch
    {
        ActivityGranularity.Day => periodStart.AddDays(1),
        ActivityGranularity.Week => periodStart.AddDays(7),
        _ => periodStart.AddMonths(1)
    };

    private static DateTimeOffset StartOfDayUtc(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // Midnight can fall in a DST gap in some zones; move forward until it is a valid local time.
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(30);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}

using LinkedInChat.Application.Conversations;

namespace LinkedInChat.UnitTests;

public class ListCursorTests
{
    [Fact]
    public void Position_with_time_round_trips_with_full_precision()
    {
        var at = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero).AddTicks(1234567);   // sub-millisecond
        var position = new ListPosition(at, "chat|with:odd/chars");

        Assert.Equal(position, ListCursor.Decode(ListCursor.Encode(position)));
    }

    [Fact]
    public void Position_without_time_round_trips() =>
        Assert.Equal(new ListPosition(null, "c4"), ListCursor.Decode(ListCursor.Encode(new ListPosition(null, "c4"))));

    [Fact]
    public void Cursor_is_url_safe() =>
        Assert.DoesNotMatch("[+/=]", ListCursor.Encode(new ListPosition(DateTimeOffset.UnixEpoch, "??>>~~"))!);

    [Fact]
    public void Null_and_empty_mean_first_page()
    {
        Assert.Null(ListCursor.Encode(null));
        Assert.Null(ListCursor.Decode(null));
        Assert.Null(ListCursor.Decode(""));
    }

    [Theory]
    [InlineData("%%%")]        // not base64
    [InlineData("YWJj")]       // "abc": no separator
    [InlineData("fGlk")]       // "|id": empty time
    [InlineData("MTJ8")]       // "12|": empty id
    [InlineData("LTF8aWQ")]    // "-1|id": negative ticks
    [InlineData("OTk5OTk5OTk5OTk5OTk5OTk5OTl8aWQ")]   // ticks beyond DateTimeOffset.MaxValue
    public void Tampered_cursor_is_rejected(string cursor) =>
        Assert.Throws<InvalidRequestException>(() => ListCursor.Decode(cursor));
}

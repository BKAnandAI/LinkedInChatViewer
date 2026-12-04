using LinkedInChat.Domain;

namespace LinkedInChat.UnitTests;

public class ChatMetricsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static Message Msg(string chat, bool sent, int minutes) =>
        new() { Id = $"{chat}-{minutes}", ChatId = chat, IsSender = sent, SentAt = T0.AddMinutes(minutes) };

    [Fact]
    public void Counts_sent_and_received()
    {
        var s = ChatMetrics.Summarize([Msg("a", true, 0), Msg("a", false, 5), Msg("a", true, 10)]);
        Assert.Equal(2, s.Sent);
        Assert.Equal(1, s.Received);
    }

    [Fact]
    public void Customer_who_replied_after_our_first_message_counts_as_responded()
    {
        var s = ChatMetrics.Summarize([Msg("a", true, 0), Msg("a", false, 5), Msg("b", true, 0)]);
        Assert.Equal(2, s.Contacted);
        Assert.Equal(1, s.Responded);
        Assert.Equal(0.5, s.ResponseRate);
    }

    [Fact]
    public void Customer_message_before_ours_is_not_a_response()
    {
        var s = ChatMetrics.Summarize([Msg("a", false, 0), Msg("a", true, 5)]);
        Assert.Equal(1, s.Contacted);
        Assert.Equal(0, s.Responded);
    }

    [Fact]
    public void Chat_where_we_never_wrote_is_not_contacted()
    {
        var s = ChatMetrics.Summarize([Msg("a", false, 0)]);
        Assert.Equal(0, s.Contacted);
        Assert.Equal(0, s.ResponseRate);
    }
}

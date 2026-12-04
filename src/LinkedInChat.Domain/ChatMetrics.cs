namespace LinkedInChat.Domain;

public sealed record EmployeeSummary(int Sent, int Received, int Contacted, int Responded, double ResponseRate);

/// <summary>Metric rules from docs/requirements/metric-definitions.md. Pure logic, no I/O.</summary>
public static class ChatMetrics
{
    public static EmployeeSummary Summarize(IEnumerable<Message> messages)
    {
        var list = messages.ToList();
        var sent = list.Count(m => m.IsSender);
        var received = list.Count - sent;

        int contacted = 0, responded = 0;
        foreach (var chat in list.GroupBy(m => m.ChatId))
        {
            var ordered = chat.OrderBy(m => m.SentAt).ToList();
            var first = ordered.FirstOrDefault(m => m.IsSender);
            if (first is null) continue;           // customer wrote first and we never contacted them

            contacted++;
            if (ordered.Any(m => !m.IsSender && m.SentAt > first.SentAt)) responded++;
        }

        var rate = contacted == 0 ? 0 : Math.Round((double)responded / contacted, 4);
        return new EmployeeSummary(sent, received, contacted, responded, rate);
    }
}

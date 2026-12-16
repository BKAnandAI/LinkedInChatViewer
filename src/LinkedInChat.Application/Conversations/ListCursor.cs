using System.Globalization;
using System.Text;

namespace LinkedInChat.Application.Conversations;

/// <summary>
/// Turns a <see cref="ListPosition"/> into the opaque cursor string the API hands out, and back.
/// Format before base64url: "{UTC ticks or -}|{id}". Ticks keep PostgreSQL's microsecond precision, so paging never skips a row.
/// </summary>
public static class ListCursor
{
    private const int MaxLength = 1024;

    public static string? Encode(ListPosition? position)
    {
        if (position is null) return null;
        var at = position.At is null ? "-" : position.At.Value.UtcTicks.ToString(CultureInfo.InvariantCulture);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{at}|{position.Id}"))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <exception cref="InvalidRequestException">The cursor was not made by <see cref="Encode"/>.</exception>
    public static ListPosition? Decode(string? cursor)
    {
        if (string.IsNullOrEmpty(cursor)) return null;
        if (cursor.Length > MaxLength) throw Invalid();

        string raw;
        try
        {
            var b64 = cursor.Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            raw = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
        }
        catch (FormatException)
        {
            throw Invalid();
        }

        var bar = raw.IndexOf('|', StringComparison.Ordinal);
        if (bar <= 0 || bar == raw.Length - 1) throw Invalid();
        var (atPart, id) = (raw[..bar], raw[(bar + 1)..]);

        if (atPart == "-") return new ListPosition(null, id);
        if (!long.TryParse(atPart, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks < DateTimeOffset.MinValue.UtcTicks || ticks > DateTimeOffset.MaxValue.UtcTicks)
            throw Invalid();
        return new ListPosition(new DateTimeOffset(ticks, TimeSpan.Zero), id);
    }

    private static InvalidRequestException Invalid() => new("cursor is not valid.");
}

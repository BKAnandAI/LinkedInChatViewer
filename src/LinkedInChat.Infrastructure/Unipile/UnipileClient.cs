using System.Text.Json.Nodes;
using LinkedInChat.Application;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Infrastructure.Unipile;

public sealed class UnipileClient : IUnipileClient
{
    private readonly HttpClient _http;

    public UnipileClient(HttpClient http, IOptions<UnipileOptions> options)
    {
        _http = http;
        _http.BaseAddress = new Uri(options.Value.BaseUrl.TrimEnd('/') + "/");
        _http.DefaultRequestHeaders.Add("X-API-KEY", options.Value.ApiKey);
    }

    public async Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct)
    {
        var root = await GetAsync("accounts?limit=100", ct);
        return Items(root)
            .Where(a => string.Equals(a["type"]?.ToString(), "LINKEDIN", StringComparison.OrdinalIgnoreCase))
            .Select(a => new UnipileAccount(a["id"]!.ToString(), a["name"]?.ToString() ?? a["id"]!.ToString()))
            .ToList();
    }

    public async Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct)
    {
        var root = await GetAsync($"chats?account_id={Uri.EscapeDataString(accountId)}&account_type=LINKEDIN&limit=20{Cur(cursor)}", ct);
        var items = Items(root)
            .Select(c => new UnipileChat(c["id"]!.ToString(), accountId, c["name"]?.ToString(), ParseTime(c["timestamp"])))
            .ToList();
        return new PagedResult<UnipileChat>(items, root?["cursor"]?.ToString());
    }

    public async Task<UnipileCustomer> GetCustomerAsync(string chatId, CancellationToken ct)
    {
        var root = await GetAsync($"chats/{Uri.EscapeDataString(chatId)}/attendees", ct);
        var other = Items(root).FirstOrDefault(a => !Truthy(a["is_self"]));
        return new UnipileCustomer(other?["provider_id"]?.ToString(), other?["name"]?.ToString() ?? "Unknown contact");
    }

    public async Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct)
    {
        var root = await GetAsync($"chats/{Uri.EscapeDataString(chatId)}/messages?limit=50{Cur(cursor)}", ct);
        var items = Items(root)
            .Select(m => new UnipileMessage(
                m["id"]!.ToString(), chatId, Truthy(m["is_sender"]), m["text"]?.ToString(),
                ParseTime(m["timestamp"]) ?? DateTimeOffset.UtcNow))
            .ToList();
        return new PagedResult<UnipileMessage>(items, root?["cursor"]?.ToString());
    }

    private async Task<JsonNode?> GetAsync(string url, CancellationToken ct)
    {
        using var res = await _http.GetAsync(url, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"Unipile {(int)res.StatusCode}: {body}", null, res.StatusCode);
        return JsonNode.Parse(body);
    }

    private static string Cur(string? cursor) => string.IsNullOrEmpty(cursor) ? "" : "&cursor=" + Uri.EscapeDataString(cursor);
    private static bool Truthy(JsonNode? n) => n?.ToString().ToLowerInvariant() is "1" or "true";
    private static DateTimeOffset? ParseTime(JsonNode? n) =>
        DateTimeOffset.TryParse(n?.ToString(), out var t) ? t.ToUniversalTime() : null;
    private static IEnumerable<JsonNode> Items(JsonNode? root) =>
        root?["items"]?.AsArray().Where(x => x is not null).Select(x => x!) ?? Enumerable.Empty<JsonNode>();
}

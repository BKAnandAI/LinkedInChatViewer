using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Infrastructure.Unipile;

/// <summary>
/// Unipile REST client (https://developer.unipile.com/reference). Errors never include the response body,
/// which can contain personal data; only the status code and Unipile's error type are kept.
/// </summary>
public sealed partial class UnipileClient : IUnipileClient
{
    private readonly HttpClient _http;

    public UnipileClient(HttpClient http, IOptions<UnipileOptions> options)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.Value.BaseUrl) || string.IsNullOrWhiteSpace(options.Value.ApiKey))
            throw new FeatureNotConfiguredException("Unipile is not configured. Set Unipile:BaseUrl and Unipile:ApiKey (user-secrets locally).");
        if (!Uri.TryCreate(options.Value.BaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
            throw new FeatureNotConfiguredException("Unipile:BaseUrl must be an https URL, so the API key is never sent in clear text.");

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
        return new PagedResult<UnipileChat>(items, NullIfEmpty(root?["cursor"]?.ToString()));
    }

    public async Task<UnipileChatAttendee?> GetChatAttendeeAsync(string chatId, CancellationToken ct)
    {
        var other = await GetOtherAttendeeAsync(chatId, ct);
        if (other is null) return null;
        var specifics = other["specifics"];
        return new UnipileChatAttendee(
            NullIfEmpty(other["provider_id"]?.ToString()),
            NullIfEmpty(other["name"]?.ToString()) ?? "Unknown contact",
            HttpsOrNull(other["picture_url"]?.ToString()),
            NullIfEmpty(specifics?["headline"]?.ToString()) ?? NullIfEmpty(specifics?["occupation"]?.ToString()));
    }

    public async Task<UnipileUserProfile?> GetUserProfileAsync(string accountId, string providerId, CancellationToken ct)
    {
        var root = await GetAsync(
            $"users/{Uri.EscapeDataString(providerId)}?account_id={Uri.EscapeDataString(accountId)}&linkedin_sections=experience", ct);
        if (root is null) return null;

        var jobs = root["work_experience"] is JsonArray arr ? arr.Where(j => j is not null).Select(j => j!).ToList() : [];
        var current = jobs.FirstOrDefault(j => Truthy(j["current"])) ?? jobs.FirstOrDefault(j => j["end"] is null) ?? jobs.FirstOrDefault();
        var name = string.Join(' ', new[] { root["first_name"]?.ToString(), root["last_name"]?.ToString() }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

        return new UnipileUserProfile(
            NullIfEmpty(name),
            NullIfEmpty(root["headline"]?.ToString()),
            HttpsOrNull(root["profile_picture_url"]?.ToString()),
            NullIfEmpty(current?["position"]?.ToString()),
            NullIfEmpty(current?["company"]?.ToString()));
    }

    public async Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct)
    {
        var root = await GetAsync($"chats/{Uri.EscapeDataString(chatId)}/messages?limit=50{Cur(cursor)}", ct);
        var items = Items(root)
            .Select(m => new UnipileMessage(
                m["id"]!.ToString(), chatId, Truthy(m["is_sender"]), m["text"]?.ToString(),
                ParseTime(m["timestamp"]) ?? DateTimeOffset.UtcNow))
            .ToList();
        return new PagedResult<UnipileMessage>(items, NullIfEmpty(root?["cursor"]?.ToString()));
    }

    public async Task<string> SendMessageAsync(string accountId, string chatId, string text, CancellationToken ct)
    {
        // multipart/form-data is the only body type the send-message reference documents.
        // account_id makes Unipile refuse the send if the chat belongs to another account.
        using var form = new MultipartFormDataContent
        {
            { new StringContent(text), "text" },
            { new StringContent(accountId), "account_id" }
        };
        using var res = await _http.PostAsync($"chats/{Uri.EscapeDataString(chatId)}/messages", form, ct);
        var root = await ReadAsync(res, ct);
        return root?["message_id"]?.ToString() ?? "";
    }

    private async Task<JsonNode?> GetOtherAttendeeAsync(string chatId, CancellationToken ct)
    {
        var root = await GetAsync($"chats/{Uri.EscapeDataString(chatId)}/attendees", ct);
        return Items(root).FirstOrDefault(a => !Truthy(a["is_self"]));
    }

    private async Task<JsonNode?> GetAsync(string url, CancellationToken ct)
    {
        using var res = await _http.GetAsync(url, ct);
        return await ReadAsync(res, ct);
    }

    private static async Task<JsonNode?> ReadAsync(HttpResponseMessage res, CancellationToken ct)
    {
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new UpstreamServiceException(ErrorMessage((int)res.StatusCode, body), res.StatusCode);
        return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body);
    }

    /// <summary>"Unipile 422 (errors/user_unreachable)". The type is kept only if it looks like an error code.</summary>
    internal static string ErrorMessage(int status, string? body)
    {
        string? type = null;
        try
        {
            type = string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body)?["type"]?.ToString();
        }
        catch (System.Text.Json.JsonException)
        {
            // Not JSON: keep the status only.
        }
        return type is not null && ErrorType().IsMatch(type) ? $"Unipile {status} ({type})" : $"Unipile {status}";
    }

    [GeneratedRegex("^[a-z0-9_/.-]{1,80}$")]
    private static partial Regex ErrorType();

    private static string Cur(string? cursor) => string.IsNullOrEmpty(cursor) ? "" : "&cursor=" + Uri.EscapeDataString(cursor);
    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
    private static string? HttpsOrNull(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? u.ToString() : null;
    private static bool Truthy(JsonNode? n) => n?.ToString().ToLowerInvariant() is "1" or "true";
    private static DateTimeOffset? ParseTime(JsonNode? n) =>
        DateTimeOffset.TryParse(n?.ToString(), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? t.ToUniversalTime() : null;
    private static IEnumerable<JsonNode> Items(JsonNode? root) =>
        root?["items"]?.AsArray().Where(x => x is not null).Select(x => x!) ?? Enumerable.Empty<JsonNode>();
}

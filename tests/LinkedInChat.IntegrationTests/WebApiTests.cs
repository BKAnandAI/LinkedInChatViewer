using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LinkedInChat.IntegrationTests;

/// <summary>
/// End-to-end HTTP tests of the Web host with Unipile, the AI model and the database replaced by fakes.
/// The "Testing" environment means no user-secrets or Development settings are loaded.
/// </summary>
public sealed class WebApiTests : IDisposable
{
    private readonly FakeUnipile _unipile = new();
    private readonly FakeSummarizer _summarizer = new();
    private readonly FakeReports _reports = new();
    private readonly FakeReadStore _store = new();
    private readonly FakeSync _sync = new();
    private readonly List<WebApplicationFactory<Program>> _factories = [];

    private HttpClient Client(bool chatUiEnabled = true)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ChatUi:Enabled", chatUiEnabled ? "true" : "false");
            b.UseSetting("Reporting:TimeZone", "Asia/Kolkata");
            b.ConfigureServices(s =>
            {
                s.RemoveAll<IUnipileClient>();
                s.RemoveAll<IChatSummarizer>();
                s.RemoveAll<IReportService>();
                s.RemoveAll<IConversationReadStore>();
                s.RemoveAll<ISyncService>();
                s.AddSingleton<IUnipileClient>(_unipile);
                s.AddSingleton<IChatSummarizer>(_summarizer);
                s.AddSingleton<IReportService>(_reports);
                s.AddSingleton<IConversationReadStore>(_store);
                s.AddSingleton<ISyncService>(_sync);
            });
        });
        _factories.Add(factory);
        return factory.CreateClient();
    }

    public void Dispose()
    {
        foreach (var f in _factories) f.Dispose();
    }

    [Fact]
    public async Task Conversation_endpoints_are_hidden_when_the_chat_ui_is_disabled()
    {
        var client = Client(chatUiEnabled: false);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/accounts")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/chats/c1/messages", new { accountId = "a", text = "x" })).StatusCode);
        Assert.Null(_unipile.Sent);
    }

    [Fact]
    public async Task Accounts_are_listed_from_the_database_with_sync_time()
    {
        var accounts = await Client().GetFromJsonAsync<JsonArray>("/api/accounts");
        Assert.Equal("Employee 1", accounts![0]!["name"]!.ToString());
        Assert.NotNull(accounts[0]!["lastSyncAt"]);
    }

    [Fact]
    public async Task Chats_and_messages_are_read_from_the_database()
    {
        var client = Client();

        var chats = await client.GetFromJsonAsync<JsonObject>("/api/accounts/acc1/chats?keywordFilter=false&q=asha");
        var messages = await client.GetFromJsonAsync<JsonObject>("/api/chats/c1/messages");

        Assert.Equal("Asha", chats!["items"]![0]!["customerName"]!.ToString());
        Assert.Equal("asha", _store.LastSearch);
        Assert.Equal("hi", messages!["items"]![0]!["text"]!.ToString());
    }

    [Fact]
    public async Task Unknown_chat_returns_404()
    {
        var res = await Client().GetAsync("/api/chats/nope/messages");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Tampered_cursor_returns_400() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Client().GetAsync("/api/chats/c1/messages?cursor=%25%25")).StatusCode);

    [Fact]
    public async Task Empty_message_returns_400_problem_details()
    {
        var res = await Client().PostAsJsonAsync("/api/chats/c1/messages", new { accountId = "acc1", text = "  " });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType!.MediaType);
        Assert.Null(_unipile.Sent);
    }

    [Fact]
    public async Task Message_is_sent_through_unipile_and_the_chat_is_synced()
    {
        var res = await Client().PostAsJsonAsync("/api/chats/c1/messages", new { accountId = "acc1", text = "Hello" });

        res.EnsureSuccessStatusCode();
        Assert.Equal(("acc1", "c1", "Hello"), _unipile.Sent);
        Assert.Equal(["c1"], _sync.SyncedChats);
    }

    [Fact]
    public async Task Upstream_failure_returns_502_without_details()
    {
        _unipile.FailSend = true;

        var res = await Client().PostAsJsonAsync("/api/chats/c1/messages", new { accountId = "acc1", text = "Hello" });
        var body = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
        Assert.Contains("Unipile 503", body, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Transport_errors_do_not_reveal_hosts()
    {
        _unipile.TransportFailure = true;

        var res = await Client().PostAsJsonAsync("/api/chats/c1/messages", new { accountId = "acc1", text = "Hello" });
        var body = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
        Assert.DoesNotContain("internal-host", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cross_site_api_requests_are_refused()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/chats/c1/summary");
        request.Headers.Add("Sec-Fetch-Site", "cross-site");

        var res = await Client().SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Dot_segment_ids_are_rejected()
    {
        var res = await Client().PostAsJsonAsync("/api/chats/c1/messages", new { accountId = "..", text = "hi" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Null(_unipile.Sent);
    }

    [Fact]
    public async Task Activity_report_is_hidden_when_the_chat_ui_is_disabled() =>
        Assert.Equal(HttpStatusCode.NotFound,
            (await Client(chatUiEnabled: false).GetAsync("/api/reports/activity?from=2026-12-01&to=2026-12-02")).StatusCode);

    [Fact]
    public async Task Summary_returns_503_when_ai_is_not_configured()
    {
        _summarizer.Configured = false;
        var res = await Client().PostAsync("/api/chats/c1/summary", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
    }

    [Fact]
    public async Task Summary_is_returned_when_configured()
    {
        var json = await (await Client().PostAsync("/api/chats/c1/summary", null)).Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal("Issue: test", json!["summary"]!.ToString());
    }

    [Fact]
    public async Task Activity_report_groups_by_week()
    {
        _reports.Stamps.Add(new MessageStamp(new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero), true));

        var json = await Client().GetFromJsonAsync<JsonObject>("/api/reports/activity?from=2026-12-01&to=2026-12-13&granularity=week");

        Assert.Equal("week", json!["granularity"]!.ToString());
        Assert.Equal(1, json["totals"]!["sent"]!.GetValue<int>());
        Assert.Equal("2026-11-30", json["buckets"]![0]!["periodStart"]!.ToString());
        Assert.Equal(2, json["buckets"]!.AsArray().Count);
    }

    [Theory]
    [InlineData("/api/reports/activity?to=2026-12-01")]
    [InlineData("/api/reports/activity?from=2026-12-02&to=2026-12-01")]
    [InlineData("/api/reports/activity?from=2026-12-01&to=2026-12-02&granularity=year")]
    public async Task Invalid_report_requests_return_400(string url) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Client().GetAsync(url)).StatusCode);

    [Fact]
    public async Task Chat_page_is_served_with_security_headers()
    {
        var res = await Client().GetAsync("/");

        res.EnsureSuccessStatusCode();
        Assert.Contains("LinkedIn Chat", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Contains("script-src 'self'", res.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
    }

    /// <summary>Only sending may reach Unipile from the Web app; reads must come from the database.</summary>
    private sealed class FakeUnipile : IUnipileClient
    {
        public bool FailSend { get; set; }
        public bool TransportFailure { get; set; }
        public (string, string, string)? Sent { get; private set; }

        public Task<string> SendMessageAsync(string accountId, string chatId, string text, CancellationToken ct)
        {
            if (TransportFailure) throw new HttpRequestException("No such host is known. (internal-host.corp:443)");
            if (FailSend) throw new UpstreamServiceException("Unipile 503", HttpStatusCode.ServiceUnavailable);
            Sent = (accountId, chatId, text);
            return Task.FromResult("m-new");
        }

        public Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct) => throw Unexpected();
        public Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct) => throw Unexpected();
        public Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct) => throw Unexpected();
        public Task<UnipileChatAttendee?> GetChatAttendeeAsync(string chatId, CancellationToken ct) => throw Unexpected();
        public Task<UnipileUserProfile?> GetUserProfileAsync(string accountId, string providerId, CancellationToken ct) => throw Unexpected();
        private static InvalidOperationException Unexpected() => new("The Web app must read from the database, not Unipile.");
    }

    private sealed class FakeReadStore : IConversationReadStore
    {
        public string? LastSearch { get; private set; }

        public Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AccountDto>>([new AccountDto("acc1", "Employee 1", DateTimeOffset.UtcNow, null)]);

        public Task<StorePage<ChatListItemDto>> GetChatsAsync(string accountId, string? keyword, string? search, ListPosition? after, int pageSize, CancellationToken ct)
        {
            LastSearch = search;
            return Task.FromResult(new StorePage<ChatListItemDto>([new ChatListItemDto("c1", accountId, "Asha", null, null, DateTimeOffset.UtcNow)], null));
        }

        public Task<CustomerProfileDto?> GetCustomerAsync(string accountId, string chatId, CancellationToken ct) =>
            Task.FromResult(accountId == "acc1" && chatId == "c1" ? new CustomerProfileDto("c1", "p1", "Asha", null, null, null, null) : null);

        public Task<bool> ChatExistsAsync(string chatId, CancellationToken ct) => Task.FromResult(chatId == "c1");

        public Task<StorePage<MessageDto>> GetMessagesAsync(string chatId, ListPosition? after, int pageSize, CancellationToken ct) =>
            Task.FromResult(new StorePage<MessageDto>(
                chatId == "c1" ? [new MessageDto("m1", false, "hi", DateTimeOffset.UtcNow)] : [], null));
    }

    private sealed class FakeSync : ISyncService
    {
        public List<string> SyncedChats { get; } = [];
        public Task<SyncResult> RunAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<int> SyncChatAsync(string chatId, CancellationToken ct)
        {
            SyncedChats.Add(chatId);
            return Task.FromResult(0);
        }
    }

    private sealed class FakeSummarizer : IChatSummarizer
    {
        public bool Configured { get; set; } = true;
        public bool IsConfigured => Configured;
        public Task<string> SummarizeAsync(IReadOnlyList<TranscriptLine> transcript, CancellationToken ct) => Task.FromResult("Issue: test");
    }

    private sealed class FakeReports : IReportService
    {
        public List<MessageStamp> Stamps { get; } = [];
        public Task<IReadOnlyList<EmployeeSummaryDto>> GetEmployeeSummariesAsync(DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EmployeeSummaryDto>>([]);
        public Task<IReadOnlyList<MessageStamp>> GetMessageStampsAsync(
            DateTimeOffset periodStart, DateTimeOffset periodEnd, string? accountId, string? chatKeyword, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MessageStamp>>(Stamps);
    }
}

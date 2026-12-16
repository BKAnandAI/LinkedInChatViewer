using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LinkedInChat.UnitTests;

public class ConversationServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    /// <summary>In-memory database view. Records the arguments of the last chat query.</summary>
    private sealed class FakeStore : IConversationReadStore
    {
        public List<MessageDto> Messages { get; } = [];
        public HashSet<string> Chats { get; } = ["c1"];
        public (string? Keyword, string? Search, ListPosition? After, int PageSize)? LastChatQuery { get; private set; }
        public ListPosition? NextChats { get; set; }

        public Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AccountDto>>([new("b", "Bea", T0, null), new("a", "anna", null, "Unipile 401")]);

        public Task<StorePage<ChatListItemDto>> GetChatsAsync(string accountId, string? keyword, string? search, ListPosition? after, int pageSize, CancellationToken ct)
        {
            LastChatQuery = (keyword, search, after, pageSize);
            return Task.FromResult(new StorePage<ChatListItemDto>([new("c1", accountId, "Asha", null, null, T0)], NextChats));
        }

        public Task<CustomerProfileDto?> GetCustomerAsync(string accountId, string chatId, CancellationToken ct) =>
            Task.FromResult(accountId == "acc" && Chats.Contains(chatId)
                ? new CustomerProfileDto(chatId, "p1", "Asha", "https://media.licdn.com/a.jpg", "Head of Procurement", "Acme", "Buyer")
                : null);

        public Task<bool> ChatExistsAsync(string chatId, CancellationToken ct) => Task.FromResult(Chats.Contains(chatId));

        public Task<StorePage<MessageDto>> GetMessagesAsync(string chatId, ListPosition? after, int pageSize, CancellationToken ct)
        {
            var newestFirst = Messages.OrderByDescending(m => m.SentAt).ToList();
            var items = newestFirst.Take(pageSize).ToList();
            var next = newestFirst.Count > pageSize ? new ListPosition(items[^1].SentAt, items[^1].Id) : null;
            return Task.FromResult(new StorePage<MessageDto>(items, next));
        }
    }

    /// <summary>Only sending may reach Unipile; every other call fails the test.</summary>
    private sealed class FakeUnipile : IUnipileClient
    {
        public (string AccountId, string ChatId, string Text)? Sent { get; private set; }

        public Task<string> SendMessageAsync(string accountId, string chatId, string text, CancellationToken ct)
        {
            Sent = (accountId, chatId, text);
            return Task.FromResult("msg-1");
        }

        public Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct) => throw Unexpected();
        public Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct) => throw Unexpected();
        public Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct) => throw Unexpected();
        public Task<UnipileChatAttendee?> GetChatAttendeeAsync(string chatId, CancellationToken ct) => throw Unexpected();
        public Task<UnipileUserProfile?> GetUserProfileAsync(string accountId, string providerId, CancellationToken ct) => throw Unexpected();
        private static InvalidOperationException Unexpected() => new("The chat UI must read from the database, not Unipile.");
    }

    private sealed class FakeSync : ISyncService
    {
        public List<string> SyncedChats { get; } = [];
        public bool Fails { get; set; }

        public Task<SyncResult> RunAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<int> SyncChatAsync(string chatId, CancellationToken ct)
        {
            SyncedChats.Add(chatId);
            return Fails ? throw new HttpRequestException("Unipile 503") : Task.FromResult(1);
        }
    }

    private sealed class FakeSummarizer(bool configured) : IChatSummarizer
    {
        public IReadOnlyList<TranscriptLine>? Received { get; private set; }
        public bool IsConfigured => configured;

        public Task<string> SummarizeAsync(IReadOnlyList<TranscriptLine> transcript, CancellationToken ct)
        {
            Received = transcript;
            return Task.FromResult("Issue: pricing");
        }
    }

    private sealed record Setup(FakeStore Store, FakeUnipile Unipile, FakeSync Sync, FakeSummarizer Summarizer, ConversationService Service);

    private static Setup Create(bool summaryConfigured = true, ConversationOptions? options = null)
    {
        var store = new FakeStore();
        var unipile = new FakeUnipile();
        var sync = new FakeSync();
        var summarizer = new FakeSummarizer(summaryConfigured);
        var service = new ConversationService(store, unipile, sync, summarizer, Options.Create(options ?? new ConversationOptions()),
            TimeProvider.System, NullLogger<ConversationService>.Instance);
        return new Setup(store, unipile, sync, summarizer, service);
    }

    [Fact]
    public async Task Accounts_come_from_the_database_sorted_by_name_with_sync_status()
    {
        var accounts = await Create().Service.GetAccountsAsync(default);

        Assert.Equal(["anna", "Bea"], accounts.Select(a => a.Name));
        Assert.Equal("Unipile 401", accounts[0].LastSyncError);
        Assert.Equal(T0, accounts[1].LastSyncAt);
    }

    [Fact]
    public async Task Keyword_filter_passes_the_configured_keyword_to_the_database()
    {
        var s = Create();

        var filtered = await s.Service.GetChatsAsync("acc", null, applyKeywordFilter: true, search: "  asha ", default);
        Assert.Equal(("Procurekey", "asha", 30), (s.Store.LastChatQuery!.Value.Keyword, s.Store.LastChatQuery.Value.Search, s.Store.LastChatQuery.Value.PageSize));
        Assert.Equal("Procurekey", filtered.Keyword);

        var unfiltered = await s.Service.GetChatsAsync("acc", null, applyKeywordFilter: false, search: " ", default);
        Assert.Equal((null, null), (s.Store.LastChatQuery!.Value.Keyword, s.Store.LastChatQuery.Value.Search));
        Assert.Null(unfiltered.Keyword);
    }

    [Fact]
    public async Task Chat_cursor_round_trips_through_the_api()
    {
        var s = Create();
        s.Store.NextChats = new ListPosition(T0, "c9");

        var page = await s.Service.GetChatsAsync("acc", null, false, null, default);
        await s.Service.GetChatsAsync("acc", page.Cursor, false, null, default);

        Assert.Equal(new ListPosition(T0, "c9"), s.Store.LastChatQuery!.Value.After);
    }

    [Theory]
    [InlineData("not-a-cursor!")]
    [InlineData("eHl6")]   // "xyz": no separator
    public async Task Bad_cursor_is_rejected(string cursor) =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => Create().Service.GetChatsAsync("acc", cursor, false, null, default));

    [Fact]
    public async Task Too_long_search_is_rejected() =>
        await Assert.ThrowsAsync<InvalidRequestException>(() => Create().Service.GetChatsAsync("acc", null, false, new string('a', 101), default));

    [Fact]
    public async Task Messages_are_returned_oldest_first_with_a_cursor_for_older_ones()
    {
        var s = Create(options: new ConversationOptions { MessagePageSize = 2 });
        s.Store.Messages.AddRange([new("m1", false, "first", T0), new("m2", true, "second", T0.AddMinutes(1)), new("m3", false, "third", T0.AddMinutes(2))]);

        var page = await s.Service.GetMessagesAsync("c1", null, default);

        Assert.Equal(["second", "third"], page.Items.Select(m => m.Text));
        Assert.Equal(new ListPosition(T0.AddMinutes(1), "m2"), ListCursor.Decode(page.Cursor));
    }

    [Fact]
    public async Task Unknown_chat_returns_not_found()
    {
        var s = Create();
        await Assert.ThrowsAsync<NotFoundException>(() => s.Service.GetMessagesAsync("nope", null, default));
        await Assert.ThrowsAsync<NotFoundException>(() => s.Service.GetCustomerProfileAsync("acc", "nope", default));
        await Assert.ThrowsAsync<NotFoundException>(() => s.Service.GetCustomerProfileAsync("other-account", "c1", default));
    }

    [Fact]
    public async Task Customer_profile_comes_from_the_database()
    {
        var p = await Create().Service.GetCustomerProfileAsync("acc", "c1", default);
        Assert.Equal(("Asha", "Head of Procurement", "Acme"), (p.Name, p.Title, p.Company));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_message_is_rejected(string? text)
    {
        var s = Create();
        await Assert.ThrowsAsync<InvalidRequestException>(() => s.Service.SendMessageAsync("acc", "c1", text, default));
        Assert.Null(s.Unipile.Sent);
    }

    [Fact]
    public async Task Too_long_message_is_rejected()
    {
        var s = Create(options: new ConversationOptions { MaxMessageLength = 5 });
        await Assert.ThrowsAsync<InvalidRequestException>(() => s.Service.SendMessageAsync("acc", "c1", "123456", default));
    }

    [Fact]
    public async Task Sending_to_a_chat_of_another_account_is_refused()
    {
        var s = Create();
        await Assert.ThrowsAsync<NotFoundException>(() => s.Service.SendMessageAsync("other-account", "c1", "Hi", default));
        Assert.Null(s.Unipile.Sent);
    }

    [Fact]
    public async Task Message_is_sent_through_unipile_then_the_chat_is_synced()
    {
        var s = Create();
        var result = await s.Service.SendMessageAsync("acc", "c1", "  Hello  ", default);

        Assert.Equal("msg-1", result.MessageId);
        Assert.Equal(("acc", "c1", "Hello"), s.Unipile.Sent);
        Assert.Equal(["c1"], s.Sync.SyncedChats);
    }

    [Fact]
    public async Task A_failed_sync_after_sending_still_reports_success()
    {
        // The message was delivered; reporting an error would invite a duplicate send.
        var s = Create();
        s.Sync.Fails = true;

        var result = await s.Service.SendMessageAsync("acc", "c1", "Hello", default);

        Assert.Equal("msg-1", result.MessageId);
    }

    [Fact]
    public async Task Summary_fails_clearly_when_not_configured() =>
        await Assert.ThrowsAsync<FeatureNotConfiguredException>(() => Create(summaryConfigured: false).Service.SummarizeAsync("c1", default));

    [Fact]
    public async Task Summary_uses_stored_text_messages_oldest_first()
    {
        var s = Create();
        s.Store.Messages.AddRange([new("m1", true, "hello", T0), new("m2", false, null, T0.AddMinutes(1)), new("m3", false, "  price?  ", T0.AddMinutes(2))]);

        var result = await s.Service.SummarizeAsync("c1", default);

        Assert.Equal("Issue: pricing", result.Summary);
        Assert.Equal(2, result.MessagesUsed);
        Assert.Equal(["hello", "price?"], s.Summarizer.Received!.Select(l => l.Text));
        Assert.True(s.Summarizer.Received![0].FromEmployee);
    }

    [Fact]
    public async Task Summary_of_chat_without_text_does_not_call_the_model()
    {
        var s = Create();
        var result = await s.Service.SummarizeAsync("c1", default);

        Assert.Equal(0, result.MessagesUsed);
        Assert.Null(s.Summarizer.Received);
    }

    [Fact]
    public async Task Summary_of_unknown_chat_returns_not_found() =>
        await Assert.ThrowsAsync<NotFoundException>(() => Create().Service.SummarizeAsync("nope", default));
}

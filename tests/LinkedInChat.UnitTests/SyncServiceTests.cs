using LinkedInChat.Application;
using LinkedInChat.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LinkedInChat.UnitTests;

public class SyncServiceTests
{
    private sealed class FakeUnipile : IUnipileClient
    {
        public List<string> ProfileLookups { get; } = [];
        public bool ProfileFails { get; set; }

        public Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<UnipileAccount>>([new UnipileAccount("acc1", "Employee 1")]);

        public Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct) =>
            Task.FromResult(new PagedResult<UnipileChat>([new UnipileChat("chat1", accountId, null, DateTimeOffset.UtcNow)], null));

        public Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct) =>
            Task.FromResult(new PagedResult<UnipileMessage>(
            [
                new UnipileMessage("m1", chatId, true, "Hello", DateTimeOffset.UtcNow.AddMinutes(-10)),
                new UnipileMessage("m2", chatId, false, "Hi", DateTimeOffset.UtcNow.AddMinutes(-5))
            ], null));

        public Task<UnipileChatAttendee?> GetChatAttendeeAsync(string chatId, CancellationToken ct) =>
            Task.FromResult<UnipileChatAttendee?>(new("p1", "Customer A", "https://media.licdn.com/a.jpg", "Buyer"));

        public Task<UnipileUserProfile?> GetUserProfileAsync(string accountId, string providerId, CancellationToken ct)
        {
            ProfileLookups.Add(providerId);
            return ProfileFails
                ? throw new HttpRequestException("Unipile 422")
                : Task.FromResult<UnipileUserProfile?>(new("Customer A", "Buyer", null, "Head of Procurement", "Acme"));
        }

        public Task<string> SendMessageAsync(string accountId, string chatId, string text, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class FakeStore : IChatStore
    {
        public Dictionary<string, Message> Messages { get; } = [];
        public Dictionary<string, Chat> Chats { get; } = [];
        public Dictionary<string, Customer> Customers { get; } = [];
        public List<string> ExtraDueCustomers { get; } = [];
        public int LookupsAlreadyUsedToday { get; set; }
        public int Failures;

        public Task UpsertAccountAsync(string id, string name, CancellationToken ct) => Task.CompletedTask;
        public Task<DateTimeOffset?> GetLastSyncAsync(string accountId, CancellationToken ct) => Task.FromResult<DateTimeOffset?>(null);

        public Task UpsertChatAsync(Chat chat, CancellationToken ct)
        {
            Chats[chat.Id] = chat;
            return Task.CompletedTask;
        }

        public Task<int> AddMessagesAsync(IReadOnlyCollection<Message> messages, CancellationToken ct) =>
            Task.FromResult(messages.Count(m => Messages.TryAdd(m.Id, m)));

        public Task MarkSyncedAsync(string accountId, DateTimeOffset? syncedAt, string? errorMessage, CancellationToken ct)
        {
            if (errorMessage is not null) Failures++;
            return Task.CompletedTask;
        }

        public Task TouchChatAsync(string chatId, DateTimeOffset at, CancellationToken ct)
        {
            if (Chats.TryGetValue(chatId, out var c) && (c.LastMessageAt is null || c.LastMessageAt < at)) c.LastMessageAt = at;
            return Task.CompletedTask;
        }

        public Task UpsertCustomerBasicsAsync(string providerId, string name, string? pictureUrl, string? headline, CancellationToken ct)
        {
            if (!Customers.TryGetValue(providerId, out var c)) Customers[providerId] = c = new Customer { ProviderId = providerId };
            (c.Name, c.PictureUrl, c.Headline) = (name, pictureUrl ?? c.PictureUrl, headline ?? c.Headline);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CustomerToRefresh>> GetCustomersToRefreshAsync(string accountId, DateTimeOffset staleBefore, int limit, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CustomerToRefresh>>(Customers.Values
                .Where(c => c.ProfileSyncedAt is null || c.ProfileSyncedAt < staleBefore)
                .Select(c => c.ProviderId)
                .Concat(ExtraDueCustomers)
                .Take(limit)
                .Select(id => new CustomerToRefresh(id, "Fallback"))
                .ToList());

        public Task<int> CountProfileLookupsSinceAsync(string accountId, DateTimeOffset since, CancellationToken ct) =>
            Task.FromResult(LookupsAlreadyUsedToday);

        public Task SaveCustomerProfileAsync(string providerId, string fallbackName, string accountId, UnipileUserProfile? profile,
            DateTimeOffset lookedUpAt, CancellationToken ct)
        {
            if (!Customers.TryGetValue(providerId, out var c)) Customers[providerId] = c = new Customer { ProviderId = providerId, Name = fallbackName };
            if (profile is not null) (c.Position, c.Company) = (profile.CurrentPosition, profile.CurrentCompany);
            c.ProfileSyncedAt = lookedUpAt;
            c.ProfileAccountId = accountId;
            return Task.CompletedTask;
        }
    }

    private static SyncService Create(FakeUnipile unipile, FakeStore store, ProfileSyncOptions? options = null) =>
        new(unipile, store, Options.Create(options ?? new ProfileSyncOptions()), TimeProvider.System, NullLogger<SyncService>.Instance);

    [Fact]
    public async Task Sync_stores_messages_once_even_when_run_twice()
    {
        var store = new FakeStore();
        var sync = Create(new FakeUnipile(), store);

        var first = await sync.RunAsync(CancellationToken.None);
        var second = await sync.RunAsync(CancellationToken.None);

        Assert.Equal(2, first.NewMessages);
        Assert.Equal(0, second.NewMessages);
        Assert.Equal(2, store.Messages.Count);
        Assert.Equal(0, store.Failures);
    }

    [Fact]
    public async Task Sync_stores_the_customer_and_their_profile_once()
    {
        var store = new FakeStore();
        var unipile = new FakeUnipile();
        var sync = Create(unipile, store);

        await sync.RunAsync(CancellationToken.None);
        await sync.RunAsync(CancellationToken.None);

        Assert.Equal("p1", store.Chats["chat1"].CustomerProviderId);
        var customer = store.Customers["p1"];
        Assert.Equal(("Customer A", "Head of Procurement", "Acme"), (customer.Name, customer.Position, customer.Company));
        Assert.Equal(["p1"], unipile.ProfileLookups);   // not looked up again within the refresh period
    }

    [Fact]
    public async Task Profile_lookups_respect_the_per_run_and_daily_caps()
    {
        var store = new FakeStore();
        store.ExtraDueCustomers.AddRange(["p2", "p3", "p4", "p5"]);
        var unipile = new FakeUnipile();

        await Create(unipile, store, new ProfileSyncOptions { MaxLookupsPerRun = 3 }).RunAsync(CancellationToken.None);
        Assert.Equal(3, unipile.ProfileLookups.Count);

        unipile.ProfileLookups.Clear();
        store.LookupsAlreadyUsedToday = 79;
        await Create(unipile, store, new ProfileSyncOptions { MaxLookupsPerRun = 3, MaxLookupsPerAccountPerDay = 80 }).RunAsync(CancellationToken.None);
        Assert.Single(unipile.ProfileLookups);

        unipile.ProfileLookups.Clear();
        store.LookupsAlreadyUsedToday = 80;
        await Create(unipile, store, new ProfileSyncOptions { MaxLookupsPerAccountPerDay = 80 }).RunAsync(CancellationToken.None);
        Assert.Empty(unipile.ProfileLookups);
    }

    [Fact]
    public async Task A_failed_profile_lookup_does_not_fail_the_sync_and_is_not_retried_at_once()
    {
        var store = new FakeStore();
        var unipile = new FakeUnipile { ProfileFails = true };
        var sync = Create(unipile, store);

        var result = await sync.RunAsync(CancellationToken.None);
        await sync.RunAsync(CancellationToken.None);

        Assert.Equal(0, result.FailedAccounts);
        Assert.NotNull(store.Customers["p1"].ProfileSyncedAt);
        Assert.Single(unipile.ProfileLookups);
    }

    [Fact]
    public async Task Syncing_one_chat_stores_new_messages_and_moves_its_activity_forward()
    {
        var store = new FakeStore();
        store.Chats["chat1"] = new Chat { Id = "chat1", AccountId = "acc1", LastMessageAt = DateTimeOffset.UtcNow.AddDays(-1) };

        var added = await Create(new FakeUnipile(), store).SyncChatAsync("chat1", CancellationToken.None);

        Assert.Equal(2, added);
        Assert.True(store.Chats["chat1"].LastMessageAt > DateTimeOffset.UtcNow.AddMinutes(-6));
    }
}

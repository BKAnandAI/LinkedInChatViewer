using LinkedInChat.Application;
using LinkedInChat.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace LinkedInChat.UnitTests;

public class SyncServiceTests
{
    private sealed class FakeUnipile : IUnipileClient
    {
        public Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<UnipileAccount>>([new UnipileAccount("acc1", "Employee 1")]);

        public Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct) =>
            Task.FromResult(new PagedResult<UnipileChat>([new UnipileChat("chat1", accountId, null, DateTimeOffset.UtcNow)], null));

        public Task<UnipileCustomer> GetCustomerAsync(string chatId, CancellationToken ct) =>
            Task.FromResult(new UnipileCustomer("p1", "Customer A"));

        public Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct) =>
            Task.FromResult(new PagedResult<UnipileMessage>(
            [
                new UnipileMessage("m1", chatId, true, "Hello", DateTimeOffset.UtcNow.AddMinutes(-10)),
                new UnipileMessage("m2", chatId, false, "Hi", DateTimeOffset.UtcNow.AddMinutes(-5))
            ], null));
    }

    private sealed class FakeStore : IChatStore
    {
        public Dictionary<string, Message> Messages { get; } = [];
        public int Failures;

        public Task UpsertAccountAsync(string id, string name, CancellationToken ct) => Task.CompletedTask;
        public Task<DateTimeOffset?> GetLastSyncAsync(string accountId, CancellationToken ct) => Task.FromResult<DateTimeOffset?>(null);
        public Task UpsertChatAsync(Chat chat, CancellationToken ct) => Task.CompletedTask;
        public Task<int> AddMessagesAsync(IReadOnlyCollection<Message> messages, CancellationToken ct) =>
            Task.FromResult(messages.Count(m => Messages.TryAdd(m.Id, m)));
        public Task MarkSyncedAsync(string accountId, DateTimeOffset? syncedAt, string? error, CancellationToken ct)
        {
            if (error is not null) Failures++;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Sync_stores_messages_once_even_when_run_twice()
    {
        var store = new FakeStore();
        var sync = new SyncService(new FakeUnipile(), store, NullLogger<SyncService>.Instance);

        var first = await sync.RunAsync(CancellationToken.None);
        var second = await sync.RunAsync(CancellationToken.None);

        Assert.Equal(2, first.NewMessages);
        Assert.Equal(0, second.NewMessages);
        Assert.Equal(2, store.Messages.Count);
        Assert.Equal(0, store.Failures);
    }
}

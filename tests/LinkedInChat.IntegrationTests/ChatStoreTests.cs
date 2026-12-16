using LinkedInChat.Domain;
using LinkedInChat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LinkedInChat.IntegrationTests;

/// <summary>
/// Runs against a real PostgreSQL database. Set LINKEDINCHAT_TEST_DB to a connection string for an
/// empty throw-away database (scripts/run-tests.ps1 -WithDb does this). Without it the test exits early.
/// </summary>
public class ChatStoreTests
{
    [Fact]
    public async Task Duplicate_messages_are_stored_once()
    {
        var conn = Environment.GetEnvironmentVariable("LINKEDINCHAT_TEST_DB");
        if (string.IsNullOrWhiteSpace(conn)) return;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(conn).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();   // same schema path as real environments

        var store = new ChatStore(db);
        await store.UpsertAccountAsync("acc1", "Employee 1", default);
        await store.UpsertChatAsync(new Chat { Id = "chat1", AccountId = "acc1", CustomerName = "Customer A" }, default);

        var batch = new[] { new Message { Id = "m1", ChatId = "chat1", IsSender = true, SentAt = DateTimeOffset.UtcNow } };
        Assert.Equal(1, await store.AddMessagesAsync(batch, default));
        Assert.Equal(0, await store.AddMessagesAsync(batch, default));
    }
}

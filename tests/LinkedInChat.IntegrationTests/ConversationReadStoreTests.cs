using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Domain;
using LinkedInChat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LinkedInChat.IntegrationTests;

/// <summary>
/// Database reads for the chat UI and the profile sync, against a real PostgreSQL. Set LINKEDINCHAT_TEST_DB to a
/// connection string for an empty throw-away database (the database is dropped and recreated). Without it these exit early.
/// </summary>
public class ConversationReadStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static async Task<AppDbContext?> FreshDbAsync()
    {
        var conn = Environment.GetEnvironmentVariable("LINKEDINCHAT_TEST_DB");
        if (string.IsNullOrWhiteSpace(conn)) return null;

        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(conn).Options);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();

        db.Accounts.Add(new LinkedInAccount { Id = "acc1", DisplayName = "Employee 1", LastSyncAt = T0 });
        db.Accounts.Add(new LinkedInAccount { Id = "acc2", DisplayName = "Employee 2" });
        db.Customers.Add(new Customer { ProviderId = "p1", Name = "Asha Rao", PictureUrl = "https://media.licdn.com/a.jpg", Headline = "Buyer", Position = "Head of Procurement", Company = "Acme" });
        db.Chats.AddRange(
            new Chat { Id = "c1", AccountId = "acc1", CustomerProviderId = "p1", CustomerName = "Asha Rao", LastMessageAt = T0.AddHours(3) },
            new Chat { Id = "c2", AccountId = "acc1", CustomerProviderId = "p2", CustomerName = "Ben 50%_off", LastMessageAt = T0.AddHours(2) },
            new Chat { Id = "c3", AccountId = "acc1", CustomerName = "Chen", LastMessageAt = T0.AddHours(2) },
            new Chat { Id = "c4", AccountId = "acc1", CustomerName = "Dana", LastMessageAt = null },
            new Chat { Id = "x1", AccountId = "acc2", CustomerProviderId = "p9", CustomerName = "Other", LastMessageAt = T0 });
        db.Messages.AddRange(
            new Message { Id = "m1", ChatId = "c1", Text = "We use PROCUREKEY", SentAt = T0 },
            new Message { Id = "m2", ChatId = "c1", IsSender = true, Text = "Great", SentAt = T0.AddMinutes(1) },
            new Message { Id = "m3", ChatId = "c1", Text = "Price?", SentAt = T0.AddMinutes(1) },
            new Message { Id = "m4", ChatId = "c2", Text = "hello", SentAt = T0 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return db;
    }

    [Fact]
    public async Task Chats_are_paged_newest_first_without_gaps_or_repeats()
    {
        await using var db = await FreshDbAsync();
        if (db is null) return;
        var store = new ConversationReadStore(db);

        var seen = new List<string>();
        ListPosition? after = null;
        do
        {
            var page = await store.GetChatsAsync("acc1", null, null, after, 1, default);
            seen.AddRange(page.Items.Select(c => c.Id));
            after = page.Next;
        } while (after is not null);

        Assert.Equal(["c1", "c2", "c3", "c4"], seen);   // c2/c3 tie on time: by id; no time last; other account excluded
    }

    [Fact]
    public async Task Chat_list_joins_the_customer_profile_and_filters_by_keyword_and_name()
    {
        await using var db = await FreshDbAsync();
        if (db is null) return;
        var store = new ConversationReadStore(db);

        var all = await store.GetChatsAsync("acc1", null, null, null, 10, default);
        Assert.Equal(("https://media.licdn.com/a.jpg", "Buyer"), (all.Items[0].CustomerPictureUrl, all.Items[0].CustomerHeadline));

        var keyword = await store.GetChatsAsync("acc1", "procurekey", null, null, 10, default);
        Assert.Equal(["c1"], keyword.Items.Select(c => c.Id));

        // % and _ in the search are literal, not wildcards.
        Assert.Equal(["c2"], (await store.GetChatsAsync("acc1", null, "50%_", null, 10, default)).Items.Select(c => c.Id));
        Assert.Empty((await store.GetChatsAsync("acc1", null, "B_n", null, 10, default)).Items);   // as a wildcard, _ would match "Ben"
    }

    [Fact]
    public async Task Messages_are_paged_newest_first_and_ties_are_stable()
    {
        await using var db = await FreshDbAsync();
        if (db is null) return;
        var store = new ConversationReadStore(db);

        var first = await store.GetMessagesAsync("c1", null, 2, default);
        Assert.Equal(["m2", "m3"], first.Items.Select(m => m.Id));
        var second = await store.GetMessagesAsync("c1", first.Next, 2, default);
        Assert.Equal(["m1"], second.Items.Select(m => m.Id));
        Assert.Null(second.Next);
    }

    [Fact]
    public async Task Customer_is_returned_only_for_the_owning_account()
    {
        await using var db = await FreshDbAsync();
        if (db is null) return;
        var store = new ConversationReadStore(db);

        var c = await store.GetCustomerAsync("acc1", "c1", default);
        Assert.Equal(("Asha Rao", "Head of Procurement", "Acme"), (c!.Name, c.Title, c.Company));
        Assert.Null(await store.GetCustomerAsync("acc2", "c1", default));

        var noProfile = await store.GetCustomerAsync("acc1", "c3", default);
        Assert.Equal(("Chen", null), (noProfile!.Name, noProfile.PictureUrl));
    }

    [Fact]
    public async Task Profile_refresh_picks_unfetched_customers_and_counts_lookups_per_account()
    {
        await using var db = await FreshDbAsync();
        if (db is null) return;
        var store = new ChatStore(db);

        // p1 has a row but was never looked up; p2 has no row yet. c3/c4 have no provider id.
        var due = await store.GetCustomersToRefreshAsync("acc1", T0, 10, default);
        Assert.Equal(["p1", "p2"], due.Select(d => d.ProviderId).Order());
        Assert.Equal("Ben 50%_off", due.Single(d => d.ProviderId == "p2").FallbackName);

        await store.SaveCustomerProfileAsync("p2", "Ben", "acc1",
            new UnipileUserProfile("Ben Ito", "CTO", "https://media.licdn.com/b.jpg", "CTO", "Globex"), T0.AddHours(5), default);
        await store.SaveCustomerProfileAsync("p1", "Asha Rao", "acc1", null, T0.AddHours(5), default);   // failed lookup

        Assert.Empty(await store.GetCustomersToRefreshAsync("acc1", T0, 10, default));
        Assert.Equal(2, await store.CountProfileLookupsSinceAsync("acc1", T0, default));
        Assert.Equal(0, await store.CountProfileLookupsSinceAsync("acc2", T0, default));

        var p1 = await db.Customers.AsNoTracking().SingleAsync(c => c.ProviderId == "p1");
        Assert.Equal("Acme", p1.Company);   // a failed lookup keeps what was stored
        var p2 = await db.Customers.AsNoTracking().SingleAsync(c => c.ProviderId == "p2");
        Assert.Equal(("Ben Ito", "Globex"), (p2.Name, p2.Company));
    }

    [Fact]
    public async Task Touch_moves_last_activity_forward_only()
    {
        await using var db = await FreshDbAsync();
        if (db is null) return;
        var store = new ChatStore(db);

        await store.TouchChatAsync("c1", T0, default);               // older: ignored
        await store.TouchChatAsync("c4", T0.AddHours(9), default);   // null: set
        var times = await db.Chats.AsNoTracking().Where(c => c.Id == "c1" || c.Id == "c4")
            .OrderBy(c => c.Id).Select(c => c.LastMessageAt).ToListAsync();
        Assert.Equal([T0.AddHours(3), T0.AddHours(9)], times);
    }
}

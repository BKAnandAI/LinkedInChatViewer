using LinkedInChat.Domain;

namespace LinkedInChat.Application;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, string? Cursor);
public sealed record UnipileAccount(string Id, string Name);
public sealed record UnipileChat(string Id, string AccountId, string? Name, DateTimeOffset? Timestamp);
public sealed record UnipileMessage(string Id, string ChatId, bool IsSender, string? Text, DateTimeOffset Timestamp);

/// <summary>The other person in a chat, from the chat attendees endpoint.</summary>
public sealed record UnipileChatAttendee(string? ProviderId, string Name, string? PictureUrl, string? Headline);

/// <summary>A LinkedIn profile from the users endpoint. Any field can be missing.</summary>
public sealed record UnipileUserProfile(string? Name, string? Headline, string? PictureUrl, string? CurrentPosition, string? CurrentCompany);

/// <summary>Port to the Unipile REST API. Implemented in Infrastructure.</summary>
public interface IUnipileClient
{
    Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct);
    Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct);
    Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct);

    /// <summary>The customer (first attendee that is not the account owner), or null when the chat has none.</summary>
    Task<UnipileChatAttendee?> GetChatAttendeeAsync(string chatId, CancellationToken ct);

    /// <summary>Profile with current position and company. Unipile recommends about 100 lookups per account per day: cache results.</summary>
    Task<UnipileUserProfile?> GetUserProfileAsync(string accountId, string providerId, CancellationToken ct);

    /// <summary>Sends a text message. Must not be retried automatically, or the customer could receive it twice.</summary>
    Task<string> SendMessageAsync(string accountId, string chatId, string text, CancellationToken ct);
}

/// <summary>A customer whose full profile should be fetched. FallbackName is the name stored on their chat.</summary>
public sealed record CustomerToRefresh(string ProviderId, string FallbackName);

/// <summary>Port to our own database for synced data.</summary>
public interface IChatStore
{
    Task UpsertAccountAsync(string id, string name, CancellationToken ct);
    Task<DateTimeOffset?> GetLastSyncAsync(string accountId, CancellationToken ct);
    Task UpsertChatAsync(Chat chat, CancellationToken ct);
    /// <summary>Inserts only messages not already stored. Returns how many were new. Safe to run concurrently.</summary>
    Task<int> AddMessagesAsync(IReadOnlyCollection<Message> messages, CancellationToken ct);
    Task MarkSyncedAsync(string accountId, DateTimeOffset? syncedAt, string? errorMessage, CancellationToken ct);

    /// <summary>Moves the chat's last activity forward to <paramref name="at"/>; never moves it back.</summary>
    Task TouchChatAsync(string chatId, DateTimeOffset at, CancellationToken ct);

    /// <summary>Creates the customer or updates name, picture and headline from chat attendee data. Null values keep what is stored.</summary>
    Task UpsertCustomerBasicsAsync(string providerId, string name, string? pictureUrl, string? headline, CancellationToken ct);

    /// <summary>Customers in this account's chats never looked up, or last looked up before <paramref name="staleBefore"/>. Never-fetched first.</summary>
    Task<IReadOnlyList<CustomerToRefresh>> GetCustomersToRefreshAsync(string accountId, DateTimeOffset staleBefore, int limit, CancellationToken ct);

    /// <summary>How many profile lookups were charged to this account since <paramref name="since"/>.</summary>
    Task<int> CountProfileLookupsSinceAsync(string accountId, DateTimeOffset since, CancellationToken ct);

    /// <summary>
    /// Records a profile lookup. With a null profile (not found or failed) only the lookup time is saved, so the
    /// customer is not looked up again until the refresh period has passed.
    /// </summary>
    Task SaveCustomerProfileAsync(string providerId, string fallbackName, string accountId, UnipileUserProfile? profile,
        DateTimeOffset lookedUpAt, CancellationToken ct);
}

public sealed record EmployeeSummaryDto(string Employee, EmployeeSummary Summary);

public interface IReportService
{
    Task<IReadOnlyList<EmployeeSummaryDto>> GetEmployeeSummariesAsync(DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct);

    /// <summary>
    /// Time and direction of every stored message in [periodStart, periodEnd). Optionally limited to one account,
    /// and to chats where at least one message contains <paramref name="chatKeyword"/> (case-insensitive).
    /// </summary>
    Task<IReadOnlyList<MessageStamp>> GetMessageStampsAsync(
        DateTimeOffset periodStart, DateTimeOffset periodEnd, string? accountId, string? chatKeyword, CancellationToken ct);
}

public sealed record SyncResult(int Accounts, int NewMessages, int FailedAccounts);

public interface ISyncService
{
    Task<SyncResult> RunAsync(CancellationToken ct);

    /// <summary>Fetches new messages for one chat, e.g. right after a message was sent. Returns how many were new.</summary>
    Task<int> SyncChatAsync(string chatId, CancellationToken ct);
}

/// <summary>Customer profile lookups made by the sync. Section "Sync:Profiles".</summary>
public sealed class ProfileSyncOptions
{
    public const string Section = "Sync:Profiles";

    /// <summary>Look a profile up again after this many days (titles change, and LinkedIn photo links expire).</summary>
    public int RefreshAfterDays { get; set; } = 7;

    /// <summary>Unipile recommends about 100 profile lookups per account per day; stay below it.</summary>
    public int MaxLookupsPerAccountPerDay { get; set; } = 80;

    /// <summary>Spread lookups over runs so each sync stays short.</summary>
    public int MaxLookupsPerRun { get; set; } = 10;
}

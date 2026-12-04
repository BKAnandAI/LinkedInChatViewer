using LinkedInChat.Domain;

namespace LinkedInChat.Application;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, string? Cursor);
public sealed record UnipileAccount(string Id, string Name);
public sealed record UnipileChat(string Id, string AccountId, string? Name, DateTimeOffset? Timestamp);
public sealed record UnipileCustomer(string? ProviderId, string Name);
public sealed record UnipileMessage(string Id, string ChatId, bool IsSender, string? Text, DateTimeOffset Timestamp);

/// <summary>Port to the Unipile REST API. Implemented in Infrastructure.</summary>
public interface IUnipileClient
{
    Task<IReadOnlyList<UnipileAccount>> GetLinkedInAccountsAsync(CancellationToken ct);
    Task<PagedResult<UnipileChat>> GetChatsAsync(string accountId, string? cursor, CancellationToken ct);
    Task<UnipileCustomer> GetCustomerAsync(string chatId, CancellationToken ct);
    Task<PagedResult<UnipileMessage>> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct);
}

/// <summary>Port to our own database for synced data.</summary>
public interface IChatStore
{
    Task UpsertAccountAsync(string id, string name, CancellationToken ct);
    Task<DateTimeOffset?> GetLastSyncAsync(string accountId, CancellationToken ct);
    Task UpsertChatAsync(Chat chat, CancellationToken ct);
    /// <summary>Inserts only messages not already stored. Returns how many were new.</summary>
    Task<int> AddMessagesAsync(IReadOnlyCollection<Message> messages, CancellationToken ct);
    Task MarkSyncedAsync(string accountId, DateTimeOffset? syncedAt, string? error, CancellationToken ct);
}

public sealed record EmployeeSummaryDto(string Employee, EmployeeSummary Summary);

public interface IReportService
{
    Task<IReadOnlyList<EmployeeSummaryDto>> GetEmployeeSummariesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}

public sealed record SyncResult(int Accounts, int NewMessages, int FailedAccounts);

public interface ISyncService
{
    Task<SyncResult> RunAsync(CancellationToken ct);
}

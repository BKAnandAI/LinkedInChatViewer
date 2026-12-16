namespace LinkedInChat.Application.Conversations;

/// <param name="LastSyncAt">When the sync last finished for this account; the UI shows how fresh the data is.</param>
/// <param name="LastSyncError">The last sync error, or null when the last run succeeded.</param>
public sealed record AccountDto(string Id, string Name, DateTimeOffset? LastSyncAt, string? LastSyncError);

public sealed record ChatListItemDto(
    string Id, string AccountId, string CustomerName, string? CustomerPictureUrl, string? CustomerHeadline, DateTimeOffset? LastMessageAt);

/// <param name="Cursor">Pass back to get the next chats. Null when there are no more.</param>
/// <param name="Keyword">The keyword the list was filtered on, or null when not filtered.</param>
public sealed record ChatListPageDto(IReadOnlyList<ChatListItemDto> Items, string? Cursor, string? Keyword);

public sealed record CustomerProfileDto(
    string ChatId, string? ProviderId, string Name, string? PictureUrl, string? Title, string? Company, string? Headline);

/// <summary>A chat message. IsSender is true when the employee (account owner) sent it.</summary>
public sealed record MessageDto(string Id, bool IsSender, string? Text, DateTimeOffset SentAt);

/// <param name="Items">Oldest first.</param>
/// <param name="Cursor">Pass back to load older messages. Null when there are no more.</param>
public sealed record MessagePageDto(IReadOnlyList<MessageDto> Items, string? Cursor);

public sealed record SentMessageDto(string MessageId);

public sealed record ChatSummaryDto(string ChatId, string Summary, int MessagesUsed, DateTimeOffset GeneratedAt);

/// <summary>Settings the chat UI needs.</summary>
public sealed record ConversationSettingsDto(string Keyword, bool KeywordFilterEnabledByDefault, int AutoRefreshSeconds, int MaxMessageLength, bool SummaryAvailable);

/// <summary>One line of a chat transcript sent to the summarizer.</summary>
public sealed record TranscriptLine(bool FromEmployee, DateTimeOffset SentAt, string Text);

public interface IConversationService
{
    ConversationSettingsDto GetSettings();
    Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct);

    /// <param name="search">Optional part of the customer's name.</param>
    Task<ChatListPageDto> GetChatsAsync(string accountId, string? cursor, bool applyKeywordFilter, string? search, CancellationToken ct);
    Task<CustomerProfileDto> GetCustomerProfileAsync(string accountId, string chatId, CancellationToken ct);
    Task<MessagePageDto> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct);
    Task<SentMessageDto> SendMessageAsync(string accountId, string chatId, string? text, CancellationToken ct);
    Task<ChatSummaryDto> SummarizeAsync(string chatId, CancellationToken ct);
}

/// <summary>Position in a newest-first list: everything strictly after (At, Id). At is null for items without a time.</summary>
public sealed record ListPosition(DateTimeOffset? At, string Id);

/// <summary>A page read from the database. Next is the position to continue from, or null at the end.</summary>
public sealed record StorePage<T>(IReadOnlyList<T> Items, ListPosition? Next);

/// <summary>
/// Read-only port to the synced conversation data. The chat UI reads only through this; Unipile is called only to send.
/// Implemented in Infrastructure.
/// </summary>
public interface IConversationReadStore
{
    Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct);

    /// <summary>Newest activity first; chats without a time come last.</summary>
    /// <param name="keyword">Only chats with a message containing this text (case-insensitive), or null.</param>
    /// <param name="search">Only chats whose customer name contains this text (case-insensitive), or null.</param>
    Task<StorePage<ChatListItemDto>> GetChatsAsync(string accountId, string? keyword, string? search, ListPosition? after, int pageSize, CancellationToken ct);

    /// <summary>Null when the chat does not exist or belongs to another account.</summary>
    Task<CustomerProfileDto?> GetCustomerAsync(string accountId, string chatId, CancellationToken ct);

    Task<bool> ChatExistsAsync(string chatId, CancellationToken ct);

    /// <summary>Newest first.</summary>
    Task<StorePage<MessageDto>> GetMessagesAsync(string chatId, ListPosition? after, int pageSize, CancellationToken ct);
}

/// <summary>Port to an AI model that summarises a chat. Implemented in Infrastructure.</summary>
public interface IChatSummarizer
{
    /// <summary>False when the provider has no endpoint or key configured.</summary>
    bool IsConfigured { get; }

    Task<string> SummarizeAsync(IReadOnlyList<TranscriptLine> transcript, CancellationToken ct);
}

/// <summary>The caller sent something invalid. Maps to HTTP 400.</summary>
public sealed class InvalidRequestException : Exception
{
    public InvalidRequestException() { }
    public InvalidRequestException(string message) : base(message) { }
    public InvalidRequestException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// An external service (Unipile, Azure OpenAI) answered with an error. The message is safe to show: it holds only
/// the service name, status code and error type, never a response body. Maps to HTTP 502.
/// </summary>
public sealed class UpstreamServiceException : HttpRequestException
{
    public UpstreamServiceException() { }
    public UpstreamServiceException(string message) : base(message) { }
    public UpstreamServiceException(string message, Exception inner) : base(message, inner) { }
    public UpstreamServiceException(string message, System.Net.HttpStatusCode? statusCode) : base(message, null, statusCode) { }
}

/// <summary>The requested chat or customer is not in the database. Maps to HTTP 404.</summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException() { }
    public NotFoundException(string message) : base(message) { }
    public NotFoundException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>An optional feature is not configured. Maps to HTTP 503.</summary>
public sealed class FeatureNotConfiguredException : Exception
{
    public FeatureNotConfiguredException() { }
    public FeatureNotConfiguredException(string message) : base(message) { }
    public FeatureNotConfiguredException(string message, Exception inner) : base(message, inner) { }
}

public sealed class ConversationOptions
{
    public const string Section = "Conversations";

    /// <summary>A chat is shown only if one of its stored messages contains this text (case-insensitive). POC-02.</summary>
    public string Keyword { get; set; } = "Procurekey";
    public bool KeywordFilterEnabledByDefault { get; set; } = true;

    public int ChatPageSize { get; set; } = 30;
    public int MessagePageSize { get; set; } = 50;

    public int MaxMessageLength { get; set; } = 8000;
    public int SummaryMaxMessages { get; set; } = 200;
    public int AutoRefreshSeconds { get; set; } = 15;
}

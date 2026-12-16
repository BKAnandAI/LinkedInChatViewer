using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Application.Conversations;

/// <summary>
/// Conversation viewer (POC parity, docs/poc-baseline.md; ADR 0002). Everything shown comes from our database, which
/// the sync Worker fills. Unipile is called only to send a message, because only Unipile can deliver it to LinkedIn;
/// the chat is then synced at once so the sent message is stored and shown.
/// </summary>
public sealed partial class ConversationService(
    IConversationReadStore store,
    IUnipileClient unipile,
    ISyncService sync,
    IChatSummarizer summarizer,
    IOptions<ConversationOptions> options,
    TimeProvider clock,
    ILogger<ConversationService> log) : IConversationService
{
    private const int MaxSearchLength = 100;
    private readonly ConversationOptions _opt = options.Value;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Message {MessageId} was sent, but syncing chat {ChatId} afterwards failed; the next sync will store it")]
    private static partial void LogSyncAfterSendFailed(ILogger logger, Exception ex, string messageId, string chatId);

    public ConversationSettingsDto GetSettings() => new(
        _opt.Keyword, _opt.KeywordFilterEnabledByDefault, _opt.AutoRefreshSeconds, _opt.MaxMessageLength, summarizer.IsConfigured);

    public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct)
    {
        var accounts = await store.GetAccountsAsync(ct);
        return accounts.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<ChatListPageDto> GetChatsAsync(string accountId, string? cursor, bool applyKeywordFilter, string? search, CancellationToken ct)
    {
        Require(accountId, nameof(accountId));
        var keyword = applyKeywordFilter && !string.IsNullOrWhiteSpace(_opt.Keyword) ? _opt.Keyword.Trim() : null;
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (term is { Length: > MaxSearchLength }) throw new InvalidRequestException($"search is longer than {MaxSearchLength} characters.");

        var page = await store.GetChatsAsync(accountId, keyword, term, ListCursor.Decode(cursor), Math.Clamp(_opt.ChatPageSize, 1, 200), ct);
        return new ChatListPageDto(page.Items, ListCursor.Encode(page.Next), keyword);
    }

    public async Task<CustomerProfileDto> GetCustomerProfileAsync(string accountId, string chatId, CancellationToken ct)
    {
        Require(accountId, nameof(accountId));
        Require(chatId, nameof(chatId));
        return await store.GetCustomerAsync(accountId, chatId, ct) ?? throw new NotFoundException("Chat not found for this account.");
    }

    public async Task<MessagePageDto> GetMessagesAsync(string chatId, string? cursor, CancellationToken ct)
    {
        Require(chatId, nameof(chatId));
        var after = ListCursor.Decode(cursor);
        var page = await store.GetMessagesAsync(chatId, after, Math.Clamp(_opt.MessagePageSize, 1, 200), ct);
        if (page.Items.Count == 0 && after is null && !await store.ChatExistsAsync(chatId, ct))
            throw new NotFoundException("Chat not found.");

        return new MessagePageDto(page.Items.OrderBy(m => m.SentAt).ThenBy(m => m.Id, StringComparer.Ordinal).ToList(), ListCursor.Encode(page.Next));
    }

    public async Task<SentMessageDto> SendMessageAsync(string accountId, string chatId, string? text, CancellationToken ct)
    {
        Require(accountId, nameof(accountId));
        Require(chatId, nameof(chatId));
        var body = text?.Trim();
        if (string.IsNullOrEmpty(body)) throw new InvalidRequestException("Message text is required.");
        if (body.Length > _opt.MaxMessageLength)
            throw new InvalidRequestException($"Message is longer than {_opt.MaxMessageLength} characters.");

        // Only chats we have synced for this account can be written to from here.
        if (await store.GetCustomerAsync(accountId, chatId, ct) is null)
            throw new NotFoundException("Chat not found for this account.");

        var id = await unipile.SendMessageAsync(accountId, chatId, body, ct);

        // The message is delivered: from here on, never report failure, or the user may send it twice.
        try
        {
            await sync.SyncChatAsync(chatId, CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogSyncAfterSendFailed(log, ex, id, chatId);
        }
        return new SentMessageDto(id);
    }

    public async Task<ChatSummaryDto> SummarizeAsync(string chatId, CancellationToken ct)
    {
        Require(chatId, nameof(chatId));
        if (!summarizer.IsConfigured)
            throw new FeatureNotConfiguredException("AI summary is not configured. Set the AzureOpenAI settings.");

        var page = await store.GetMessagesAsync(chatId, null, Math.Max(1, _opt.SummaryMaxMessages), ct);
        if (page.Items.Count == 0 && !await store.ChatExistsAsync(chatId, ct))
            throw new NotFoundException("Chat not found.");

        var transcript = page.Items
            .Where(m => !string.IsNullOrWhiteSpace(m.Text))
            .OrderBy(m => m.SentAt)
            .Select(m => new TranscriptLine(m.IsSender, m.SentAt, m.Text!.Trim()))
            .ToList();

        var summary = transcript.Count == 0
            ? "This chat has no text messages to summarise."
            : await summarizer.SummarizeAsync(transcript, ct);

        return new ChatSummaryDto(chatId, summary, transcript.Count, clock.GetUtcNow());
    }

    /// <summary>Ids go into Unipile URL paths when sending: reject empty, dot-segment, over-long or control/whitespace values.</summary>
    private static void Require(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidRequestException($"{name} is required.");
        if (value is "." or ".." || value.Length > 256 || value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            throw new InvalidRequestException($"{name} is not a valid id.");
    }
}

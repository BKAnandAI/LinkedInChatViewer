using LinkedInChat.Application.Conversations;
using LinkedInChat.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInChat.Web.Controllers;

public sealed record SendMessageRequest(string AccountId, string? Text);

/// <summary>Conversation viewer (POC parity). Reads the synced database; only sending calls Unipile. Thin: all rules live in IConversationService.</summary>
[ApiController]
[Route("api")]
[ServiceFilter(typeof(ChatUiEnabledFilter))]
public sealed class ConversationsController(IConversationService conversations) : ControllerBase
{
    [HttpGet("conversation-settings")]
    public ActionResult<ConversationSettingsDto> Settings() => conversations.GetSettings();

    [HttpGet("accounts")]
    public async Task<ActionResult<IReadOnlyList<AccountDto>>> Accounts(CancellationToken ct) =>
        Ok(await conversations.GetAccountsAsync(ct));

    /// <param name="accountId">Unipile account id.</param>
    /// <param name="cursor">From the previous page.</param>
    /// <param name="keywordFilter">Show only chats containing the configured keyword. Defaults to the configured default.</param>
    /// <param name="q">Optional part of the customer's name.</param>
    [HttpGet("accounts/{accountId}/chats")]
    public async Task<ActionResult<ChatListPageDto>> Chats(
        string accountId, [FromQuery] string? cursor, [FromQuery] bool? keywordFilter, [FromQuery] string? q, CancellationToken ct) =>
        await conversations.GetChatsAsync(accountId, cursor, keywordFilter ?? conversations.GetSettings().KeywordFilterEnabledByDefault, q, ct);

    [HttpGet("accounts/{accountId}/chats/{chatId}/customer")]
    public async Task<ActionResult<CustomerProfileDto>> Customer(string accountId, string chatId, CancellationToken ct) =>
        await conversations.GetCustomerProfileAsync(accountId, chatId, ct);

    [HttpGet("chats/{chatId}/messages")]
    public async Task<ActionResult<MessagePageDto>> Messages(string chatId, [FromQuery] string? cursor, CancellationToken ct) =>
        await conversations.GetMessagesAsync(chatId, cursor, ct);

    [HttpPost("chats/{chatId}/messages")]
    public async Task<ActionResult<SentMessageDto>> Send(string chatId, [FromBody] SendMessageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await conversations.SendMessageAsync(request.AccountId, chatId, request.Text, ct);
    }

    [HttpPost("chats/{chatId}/summary")]
    public async Task<ActionResult<ChatSummaryDto>> Summary(string chatId, CancellationToken ct) =>
        await conversations.SummarizeAsync(chatId, ct);
}

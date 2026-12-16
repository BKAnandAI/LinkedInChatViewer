using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace LinkedInChat.Web.Infrastructure;

public sealed class ChatUiOptions
{
    public const string Section = "ChatUi";

    /// <summary>
    /// Turns on the conversation viewer APIs (read all chats, send messages, AI summary). There is no sign-in yet
    /// (gap G-02), so this is false by default and true only in appsettings.Development.json.
    /// </summary>
    public bool Enabled { get; set; }
}

/// <summary>Returns 404 for conversation endpoints unless ChatUi:Enabled is true.</summary>
public sealed class ChatUiEnabledFilter(IOptions<ChatUiOptions> options) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!options.Value.Enabled) context.Result = new NotFoundResult();
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}

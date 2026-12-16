namespace LinkedInChat.Domain;

public class Employee
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public string? Team { get; set; }
}

/// <summary>A LinkedIn account connected in Unipile. Id is the Unipile account id.</summary>
public class LinkedInAccount
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int? EmployeeId { get; set; }
    public DateTimeOffset? LastSyncAt { get; set; }
    public string? LastError { get; set; }
}

/// <summary>One conversation between an account and a customer. Id is the Unipile chat id.</summary>
public class Chat
{
    public string Id { get; set; } = "";
    public string AccountId { get; set; } = "";
    public string? CustomerProviderId { get; set; }
    public string CustomerName { get; set; } = "";
    public DateTimeOffset? LastMessageAt { get; set; }
}

/// <summary>
/// A LinkedIn member who chats with our employees. One row per person, shared by all their chats
/// (Chat.CustomerProviderId points here). PictureUrl is a link to LinkedIn's copy of the photo, never the image itself.
/// </summary>
public class Customer
{
    public string ProviderId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? PictureUrl { get; set; }
    public string? Headline { get; set; }
    public string? Position { get; set; }
    public string? Company { get; set; }

    /// <summary>When the full profile was last fetched. Null until the first lookup.</summary>
    public DateTimeOffset? ProfileSyncedAt { get; set; }

    /// <summary>The account whose Unipile quota paid for the last lookup; used to cap lookups per account per day.</summary>
    public string? ProfileAccountId { get; set; }
}

/// <summary>Id is the Unipile message id, which makes every message unique.</summary>
public class Message
{
    public string Id { get; set; } = "";
    public string ChatId { get; set; } = "";
    public bool IsSender { get; set; }
    public string? Text { get; set; }
    public DateTimeOffset SentAt { get; set; }
}

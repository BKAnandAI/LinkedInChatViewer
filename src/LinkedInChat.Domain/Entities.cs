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

/// <summary>Id is the Unipile message id, which makes every message unique.</summary>
public class Message
{
    public string Id { get; set; } = "";
    public string ChatId { get; set; } = "";
    public bool IsSender { get; set; }
    public string? Text { get; set; }
    public DateTimeOffset SentAt { get; set; }
}

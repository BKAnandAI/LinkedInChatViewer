namespace LinkedInChat.Infrastructure.Unipile;

public sealed class UnipileOptions
{
    public const string Section = "Unipile";
    public string BaseUrl { get; set; } = "";   // e.g. https://api1.unipile.com:13111/api/v1
    public string ApiKey { get; set; } = "";    // from Key Vault or user-secrets, never from Git
}

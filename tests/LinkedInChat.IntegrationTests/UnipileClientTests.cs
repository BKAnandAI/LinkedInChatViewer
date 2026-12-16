using System.Net;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Infrastructure.Unipile;
using Microsoft.Extensions.Options;

namespace LinkedInChat.IntegrationTests;

/// <summary>Contract tests for the Unipile JSON mapping, with recorded-style responses. No network.</summary>
public class UnipileClientTests
{
    private static (UnipileClient Client, StubHttpHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHttpHandler(respond);
        var client = new UnipileClient(new HttpClient(handler),
            Options.Create(new UnipileOptions { BaseUrl = "https://api.example.test/api/v1/", ApiKey = "test-key" }));
        return (client, handler);
    }

    [Fact]
    public async Task Send_posts_multipart_text_and_account_id_and_returns_message_id()
    {
        var (client, handler) = Create(_ => StubHttpHandler.Json("""{"object":"MessageSent","message_id":"m-42"}""", HttpStatusCode.Created));

        var id = await client.SendMessageAsync("acc 1", "chat/1", "Hello there", default);

        Assert.Equal("m-42", id);
        var (req, body) = handler.Requests.Single();
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal("https://api.example.test/api/v1/chats/chat%2F1/messages", req.RequestUri!.ToString());
        Assert.Equal("multipart/form-data", req.Content!.Headers.ContentType!.MediaType);
        Assert.Contains("name=text", body, StringComparison.Ordinal);
        Assert.Contains("Hello there", body, StringComparison.Ordinal);
        Assert.Contains("name=account_id", body, StringComparison.Ordinal);
        Assert.Contains("acc 1", body, StringComparison.Ordinal);
        Assert.Equal("test-key", req.Headers.GetValues("X-API-KEY").Single());
    }

    [Fact]
    public async Task Errors_keep_status_and_error_type_but_never_the_body()
    {
        var (client, _) = Create(_ => StubHttpHandler.Json(
            """{"type":"errors/user_unreachable","detail":"John Smith (john@example.com) cannot be reached"}""",
            HttpStatusCode.UnprocessableEntity));

        var ex = await Assert.ThrowsAsync<UpstreamServiceException>(() => client.SendMessageAsync("a", "c", "x", default));

        Assert.Equal("Unipile 422 (errors/user_unreachable)", ex.Message);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.StatusCode);
        Assert.DoesNotContain("john", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("not json at all, with secrets", "Unipile 500")]
    [InlineData("""{"type":"<script>alert(1)</script>"}""", "Unipile 500")]
    [InlineData("", "Unipile 500")]
    public void Error_message_drops_unexpected_content(string body, string expected) =>
        Assert.Equal(expected, UnipileClient.ErrorMessage(500, body));

    [Fact]
    public async Task Attendee_is_the_first_non_self_attendee_with_picture_and_headline()
    {
        var (client, _) = Create(_ => StubHttpHandler.Json("""
            {"items":[
              {"id":"1","provider_id":"me","name":"Employee","is_self":1},
              {"id":"2","provider_id":"ACoAAB","name":"Jane Buyer","is_self":0,
               "picture_url":"https://media.licdn.com/jane.jpg",
               "specifics":{"provider":"LINKEDIN","occupation":"Buyer at Acme","headline":null}}
            ]}
            """));

        var a = await client.GetChatAttendeeAsync("c1", default);

        Assert.Equal(new Application.UnipileChatAttendee("ACoAAB", "Jane Buyer", "https://media.licdn.com/jane.jpg", "Buyer at Acme"), a);
    }

    [Fact]
    public async Task Non_https_picture_urls_are_dropped()
    {
        var (client, _) = Create(_ => StubHttpHandler.Json(
            """{"items":[{"provider_id":"x","name":"X","is_self":false,"picture_url":"javascript:alert(1)"}]}"""));

        var a = await client.GetChatAttendeeAsync("c1", default);

        Assert.Null(a!.PictureUrl);
    }

    [Fact]
    public async Task Profile_uses_the_current_job()
    {
        var (client, handler) = Create(_ => StubHttpHandler.Json("""
            {"first_name":"Jane","last_name":"Buyer","headline":"Procurement leader",
             "profile_picture_url":"https://media.licdn.com/p.jpg",
             "work_experience":[
               {"position":"Analyst","company":"OldCo","current":false,"end":"2020"},
               {"position":"Head of Procurement","company":"Acme","current":true}
             ]}
            """));

        var p = await client.GetUserProfileAsync("acc1", "ACoAAB", default);

        Assert.Equal(new Application.UnipileUserProfile("Jane Buyer", "Procurement leader", "https://media.licdn.com/p.jpg", "Head of Procurement", "Acme"), p);
        Assert.Equal("/api/v1/users/ACoAAB", handler.Requests.Single().Request.RequestUri!.AbsolutePath);
        Assert.Contains("account_id=acc1", handler.Requests.Single().Request.RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Empty_cursor_means_no_more_pages()
    {
        var (client, _) = Create(_ => StubHttpHandler.Json("""{"items":[],"cursor":""}"""));

        var page = await client.GetMessagesAsync("c1", null, default);

        Assert.Null(page.Cursor);
    }

    [Fact]
    public void Plain_http_base_url_is_refused() =>
        Assert.Throws<FeatureNotConfiguredException>(() => new UnipileClient(new HttpClient(),
            Options.Create(new UnipileOptions { BaseUrl = "http://api.example.test/api/v1", ApiKey = "k" })));

    [Fact]
    public void Missing_configuration_fails_with_a_clear_message()
    {
        var ex = Assert.Throws<FeatureNotConfiguredException>(() =>
            new UnipileClient(new HttpClient(), Options.Create(new UnipileOptions())));
        Assert.Contains("Unipile:ApiKey", ex.Message, StringComparison.Ordinal);
    }
}

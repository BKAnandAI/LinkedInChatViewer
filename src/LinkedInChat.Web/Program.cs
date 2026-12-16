using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using LinkedInChat.Application;
using LinkedInChat.Application.Conversations;
using LinkedInChat.Application.Reports;
using LinkedInChat.Infrastructure;
using LinkedInChat.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication().AddInfrastructure(builder.Configuration);
builder.Services.Configure<ConversationOptions>(builder.Configuration.GetSection(ConversationOptions.Section));
builder.Services.Configure<ReportingOptions>(builder.Configuration.GetSection(ReportingOptions.Section));
builder.Services.Configure<ChatUiOptions>(builder.Configuration.GetSection(ChatUiOptions.Section));
builder.Services.AddScoped<ChatUiEnabledFilter>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// Reads come from our database. Sending (a Unipile call that reaches LinkedIn) and AI summaries (paid model calls)
// are capped harder per client, to protect the LinkedIn accounts and the Azure OpenAI budget.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
    {
        var path = ctx.Request.Path;
        if (!path.StartsWithSegments("/api")) return RateLimitPartition.GetNoLimiter("static");
        var client = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var heavy = HttpMethods.IsPost(ctx.Request.Method)
            && (path.Value!.EndsWith("/messages", StringComparison.OrdinalIgnoreCase) || path.Value.EndsWith("/summary", StringComparison.OrdinalIgnoreCase));
        return heavy
            ? RateLimitPartition.GetFixedWindowLimiter("heavy:" + client, _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) })
            : RateLimitPartition.GetFixedWindowLimiter("api:" + client, _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) });
    });
});

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    // No inline script or style in wwwroot, so a strict policy works. Profile pictures come from LinkedIn's CDN.
    var h = context.Response.Headers;
    h["Content-Security-Policy"] =
        "default-src 'self'; img-src 'self' https://*.licdn.com data:; style-src 'self'; script-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
    h["X-Content-Type-Options"] = "nosniff";
    h["Referrer-Policy"] = "no-referrer";
    h["X-Frame-Options"] = "DENY";

    // There is no sign-in yet (G-02): refuse API calls that a browser marks as coming from another site
    // (cross-site form posts, DNS-rebinding pages). Same-origin calls from our own pages are unaffected.
    if (context.Request.Path.StartsWithSegments("/api")
        && string.Equals(context.Request.Headers["Sec-Fetch-Site"], "cross-site", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next();
});

app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTimeOffset.UtcNow }));

// TODO (Phase 1, gap G-02): company sign-in and role-based authorization before exposing this app beyond localhost.
app.Run();

public partial class Program;   // for WebApplicationFactory in integration tests

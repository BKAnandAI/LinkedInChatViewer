using LinkedInChat.Application;
using LinkedInChat.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication().AddInfrastructure(builder.Configuration);
builder.Services.AddControllers();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();   // drop the Phase 1 proof-of-concept UI into wwwroot/
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTimeOffset.UtcNow }));

// TODO (Phase 1): company sign-in and role-based authorization before exposing /api/reports.
app.Run();

public partial class Program;   // for WebApplicationFactory in integration tests

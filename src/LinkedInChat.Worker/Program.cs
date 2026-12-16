using LinkedInChat.Application;
using LinkedInChat.Infrastructure;
using LinkedInChat.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication().AddInfrastructure(builder.Configuration);
builder.Services.Configure<SyncOptions>(builder.Configuration.GetSection("Sync"));
builder.Services.Configure<ProfileSyncOptions>(builder.Configuration.GetSection(ProfileSyncOptions.Section));
builder.Services.AddHostedService<SyncWorker>();

await builder.Build().RunAsync();

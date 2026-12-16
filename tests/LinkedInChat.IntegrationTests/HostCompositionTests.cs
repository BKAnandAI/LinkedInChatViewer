using LinkedInChat.Application;
using LinkedInChat.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LinkedInChat.IntegrationTests;

/// <summary>
/// The Worker and MCP hosts register only AddApplication + AddInfrastructure (plus logging from the host builder).
/// Every service must be constructible from that alone, otherwise those hosts fail at startup in Development.
/// </summary>
public class HostCompositionTests
{
    [Fact]
    public void Application_and_infrastructure_resolve_without_web_host_extras()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=localhost;Database=unused"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication().AddInfrastructure(config);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.NotNull(provider);
    }
}

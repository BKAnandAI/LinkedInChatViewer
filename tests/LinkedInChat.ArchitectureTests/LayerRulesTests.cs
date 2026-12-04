using System.Reflection;
using LinkedInChat.Application;
using LinkedInChat.Domain;
using NetArchTest.Rules;

namespace LinkedInChat.ArchitectureTests;

/// <summary>Dependency rule: Domain <- Application <- Infrastructure <- Web / Worker / Mcp.</summary>
public class LayerRulesTests
{
    private static readonly Assembly DomainAsm = typeof(Message).Assembly;
    private static readonly Assembly ApplicationAsm = typeof(ISyncService).Assembly;

    [Fact]
    public void Domain_depends_on_nothing_else_in_the_solution()
    {
        var result = Types.InAssembly(DomainAsm).ShouldNot()
            .HaveDependencyOnAny("LinkedInChat.Application", "LinkedInChat.Infrastructure", "LinkedInChat.Web",
                                 "LinkedInChat.Worker", "LinkedInChat.Mcp", "Microsoft.EntityFrameworkCore")
            .GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Application_does_not_depend_on_Infrastructure_or_hosts()
    {
        var result = Types.InAssembly(ApplicationAsm).ShouldNot()
            .HaveDependencyOnAny("LinkedInChat.Infrastructure", "LinkedInChat.Web", "LinkedInChat.Worker",
                                 "LinkedInChat.Mcp", "Microsoft.EntityFrameworkCore")
            .GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }
}

using LifeOs.Application.Capture;
using LifeOs.Domain;

namespace LifeOs.Tests;

/// <summary>
/// Guards the transport-neutral boundary (epic invariant 10): the domain and application
/// assemblies must not depend on a transport such as System.CommandLine or ASP.NET Core, nor on
/// the persistence the Infrastructure project keeps behind their ports (code review CR191).
/// </summary>
public sealed class LayeringTests
{
    private static readonly string[] Forbidden =
    [
        "System.CommandLine",
        "Microsoft.Extensions.Hosting",
        "Microsoft.AspNetCore",
        "Npgsql",
        "Dapper",
        "LifeOs.Infrastructure",
        "LifeOs.Contracts",
        "LifeOs.Api",
        "LifeOs.Cli",
    ];

    [Theory]
    [InlineData(typeof(CaptureService))]   // Application
    [InlineData(typeof(NewEvent))]         // Domain
    public void Assembly_references_no_transport_or_persistence(Type typeInAssembly)
    {
        var referenced = typeInAssembly.Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => Forbidden.Any(f => name == f || name.StartsWith(f + ".", StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(referenced);
    }

    [Fact]
    public void The_domain_references_no_project_above_it()
    {
        var referenced = typeof(NewEvent).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.DoesNotContain("LifeOs.Application", referenced);
    }
}

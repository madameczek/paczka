using System.Reflection;
using NetArchTest.Rules;

namespace Paczka.Architecture.Tests;

/// <summary>
/// Clean Architecture by folders (D22): the compiler cannot check layer rules inside one project, these tests do.
/// Rules from src/paczka/CLAUDE.md.
/// </summary>
public sealed class LayerRulesTests
{
    private static readonly Assembly Services = typeof(Paczka.Services.Modules).Assembly;
    private static readonly Assembly Api = typeof(Paczka.Api.Rest.LabelResponse).Assembly;

    private static void ShouldPass(NetArchTest.Rules.TestResult result) =>
        (result.FailingTypeNames ?? []).Should().BeEmpty();

    [Theory]
    [InlineData("Points")]
    [InlineData("Labels")]
    public void Core_NeverReferences_InfrastructureOrDataAccess(string module) =>
        ShouldPass(Types.InAssembly(Services)
            .That().ResideInNamespace($"Paczka.Services.{module}.Core")
            .ShouldNot().HaveDependencyOnAny(
                $"Paczka.Services.{module}.Infrastructure", "Paczka.Services.Shared.Infrastructure",
                "Dapper", "Microsoft.Data.SqlClient", "System.Data.SqlClient")
            .GetResult());

    [Fact]
    public void Domain_HasNoIoOrFrameworkDependencies() =>
        ShouldPass(Types.InAssembly(Services)
            .That().ResideInNamespaceEndingWith(".Domain")
            .ShouldNot().HaveDependencyOnAny(
                "Dapper", "Microsoft.Data.SqlClient", "Microsoft.Extensions.Caching", "FluentValidation", "System.Net.Http",
                "Paczka.Services.Points.Core", "Paczka.Services.Labels.Core")
            .GetResult());

    [Fact]
    public void Services_NeverReference_Fronts() =>
        ShouldPass(Types.InAssembly(Services)
            .ShouldNot().HaveDependencyOnAny("Paczka.Api", "Microsoft.AspNetCore")
            .GetResult());

    [Fact]
    public void ApiEndpoints_NeverUse_DataAccessDirectly() =>
        ShouldPass(Types.InAssembly(Api)
            .That().ResideInNamespace("Paczka.Api.Rest")
            .ShouldNot().HaveDependencyOnAny("Dapper", "Microsoft.Data.SqlClient", "Paczka.Services.Points.Infrastructure",
                "Paczka.Services.Labels.Infrastructure")
            .GetResult());

    [Fact]
    public void Handlers_AreSealed() =>
        ShouldPass(Types.InAssembly(Services)
            .That().ImplementInterface(typeof(Paczka.Services.Shared.Core.IHandler))
            .Should().BeSealed()
            .GetResult());
}

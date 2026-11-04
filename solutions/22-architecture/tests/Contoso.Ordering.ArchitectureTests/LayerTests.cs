using System.Reflection;
using Contoso.Ordering.Application;
using Contoso.Ordering.Domain;
using Contoso.Ordering.Infrastructure;
using NetArchTest.Rules;

namespace Contoso.Ordering.ArchitectureTests;

// Exercise 1: the dependency rule, enforced on every build. If someone adds
// "using Microsoft.EntityFrameworkCore;" to the domain, this fails.
public class LayerTests
{
    private static readonly Assembly Domain = typeof(Order).Assembly;
    private static readonly Assembly Application = typeof(PlaceOrderHandler).Assembly;
    private static readonly Assembly Infrastructure = typeof(OrderingDbContext).Assembly;

    private static void ShouldPass(NetArchTest.Rules.TestResult result) =>
        result.IsSuccessful.ShouldBeTrue($"Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");

    [Fact]
    public void Domain_DependsOnNothingFromOuterLayers() =>
        ShouldPass(Types.InAssembly(Domain).ShouldNot().HaveDependencyOnAny(
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Dapper",
            "Contoso.Ordering.Application", "Contoso.Ordering.Infrastructure", "Contoso.Ordering.Api").GetResult());

    [Fact]
    public void Application_DoesNotDependOnInfrastructureOrFrameworks() =>
        ShouldPass(Types.InAssembly(Application).ShouldNot().HaveDependencyOnAny(
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Dapper",
            "Contoso.Ordering.Infrastructure", "Contoso.Ordering.Api").GetResult());

    [Fact]
    public void Infrastructure_DoesNotDependOnTheApi() =>
        ShouldPass(Types.InAssembly(Infrastructure).ShouldNot().HaveDependencyOnAny(
            "Microsoft.AspNetCore", "Contoso.Ordering.Api").GetResult());

    // Sanity check: proves the tool really sees dependencies, so the rules above can't pass by accident.
    [Fact]
    public void Sanity_InfrastructureDoesDependOnEfCore() =>
        Types.InAssembly(Infrastructure).That().HaveName(nameof(OrderingDbContext))
            .Should().HaveDependencyOn("Microsoft.EntityFrameworkCore").GetResult().IsSuccessful.ShouldBeTrue();

    [Fact]
    public void RepositoryImplementations_AreInternal() =>
        ShouldPass(Types.InAssembly(Infrastructure).That().ImplementInterface(typeof(IOrderRepository))
            .ShouldNot().BePublic().GetResult());

    [Fact]
    public void DomainEntities_HaveNoPublicSetters()
    {
        var offenders = Domain.GetTypes()
            .Where(t => t.IsClass && t.Namespace == "Contoso.Ordering.Domain")
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.SetMethod is { IsPublic: true } && !p.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit"))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }
}

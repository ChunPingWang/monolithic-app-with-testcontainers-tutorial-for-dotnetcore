using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

public class LayerDependencyTests
{
    [Theory]
    [InlineData("Product")]
    [InlineData("Payment")]
    [InlineData("Inventory")]
    public void Domain_must_not_depend_on_Application_or_Infrastructure(string module)
    {
        var domain = Resolve(module, "Domain");
        var forbidden = new[] { $"{module}.Application", $"{module}.Infrastructure" };

        var result = Types.InAssembly(domain)
            .Should()
            .NotHaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{module}.Domain must not reference its Application/Infrastructure. Offending: {Join(result.FailingTypeNames)}");
    }

    [Theory]
    [InlineData("Product")]
    [InlineData("Payment")]
    [InlineData("Inventory")]
    public void Application_must_not_depend_on_Infrastructure(string module)
    {
        var application = Resolve(module, "Application");
        var forbidden = new[] { $"{module}.Infrastructure" };

        var result = Types.InAssembly(application)
            .Should()
            .NotHaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{module}.Application must not reference {module}.Infrastructure. Offending: {Join(result.FailingTypeNames)}");
    }

    private static System.Reflection.Assembly Resolve(string module, string layer) =>
        (module, layer) switch
        {
            ("Product", "Domain") => ModuleAssemblies.ProductDomain,
            ("Product", "Application") => ModuleAssemblies.ProductApplication,
            ("Payment", "Domain") => ModuleAssemblies.PaymentDomain,
            ("Payment", "Application") => ModuleAssemblies.PaymentApplication,
            ("Inventory", "Domain") => ModuleAssemblies.InventoryDomain,
            ("Inventory", "Application") => ModuleAssemblies.InventoryApplication,
            _ => throw new ArgumentOutOfRangeException(),
        };

    private static string Join(IEnumerable<string>? names) =>
        names is null ? "(none)" : string.Join(", ", names);
}

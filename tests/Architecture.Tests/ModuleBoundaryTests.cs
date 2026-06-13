using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

public class ModuleBoundaryTests
{
    [Theory]
    [InlineData("Product", new[] { "Payment", "Inventory" })]
    [InlineData("Payment", new[] { "Product", "Inventory" })]
    [InlineData("Inventory", new[] { "Product", "Payment" })]
    public void Domain_layer_must_not_depend_on_sibling_modules(string self, string[] siblings)
    {
        var assembly = self switch
        {
            "Product" => ModuleAssemblies.ProductDomain,
            "Payment" => ModuleAssemblies.PaymentDomain,
            "Inventory" => ModuleAssemblies.InventoryDomain,
            _ => throw new ArgumentOutOfRangeException(nameof(self)),
        };

        var forbidden = siblings.Select(s => s + ".").ToArray();

        var result = Types.InAssembly(assembly)
            .Should()
            .NotHaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{self}.Domain must not depend on sibling modules. Offending: {Join(result.FailingTypeNames)}");
    }

    [Theory]
    [InlineData("Product", new[] { "Payment", "Inventory" })]
    [InlineData("Payment", new[] { "Product", "Inventory" })]
    [InlineData("Inventory", new[] { "Product", "Payment" })]
    public void Application_layer_must_not_depend_on_sibling_modules(string self, string[] siblings)
    {
        var assembly = self switch
        {
            "Product" => ModuleAssemblies.ProductApplication,
            "Payment" => ModuleAssemblies.PaymentApplication,
            "Inventory" => ModuleAssemblies.InventoryApplication,
            _ => throw new ArgumentOutOfRangeException(nameof(self)),
        };

        var forbidden = siblings.Select(s => s + ".").ToArray();

        var result = Types.InAssembly(assembly)
            .Should()
            .NotHaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{self}.Application must not depend on sibling modules. Offending: {Join(result.FailingTypeNames)}");
    }

    private static string Join(IEnumerable<string>? names) =>
        names is null ? "(none)" : string.Join(", ", names);
}

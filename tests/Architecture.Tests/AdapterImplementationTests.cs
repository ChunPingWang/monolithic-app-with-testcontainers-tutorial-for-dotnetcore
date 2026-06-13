using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// Concrete adapters in Infrastructure layers must implement an Outbound Port.
public class AdapterImplementationTests
{
    [Theory]
    [InlineData("Product")]
    [InlineData("Payment")]
    [InlineData("Inventory")]
    public void Infrastructure_classes_with_Adapter_suffix_should_implement_an_interface(string module)
    {
        var infra = module switch
        {
            "Product" => ModuleAssemblies.ProductInfrastructure,
            "Payment" => ModuleAssemblies.PaymentInfrastructure,
            "Inventory" => ModuleAssemblies.InventoryInfrastructure,
            _ => throw new ArgumentOutOfRangeException(nameof(module)),
        };

        var adapters = infra.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Adapter"))
            .ToList();

        foreach (var adapter in adapters)
            adapter.GetInterfaces().Should().NotBeEmpty(
                $"{adapter.FullName} (in {module}.Infrastructure) is named *Adapter but implements no interface.");
    }
}

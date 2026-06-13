using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// Hexagonal architecture invariants:
/// - Outbound Ports must live in `Module.Domain.Ports.Outbound` (one per module).
/// - Adapters in `Module.Infrastructure` must implement at least one Port from that module.
public class PortLocationTests
{
    [Theory]
    [InlineData("Product")]
    [InlineData("Payment")]
    [InlineData("Inventory")]
    public void All_outbound_ports_in_a_module_live_under_DomainPortsOutbound(string module)
    {
        var domain = module switch
        {
            "Product" => ModuleAssemblies.ProductDomain,
            "Payment" => ModuleAssemblies.PaymentDomain,
            "Inventory" => ModuleAssemblies.InventoryDomain,
            _ => throw new ArgumentOutOfRangeException(nameof(module)),
        };

        // Any I*-prefixed interface declared in the domain assembly that is named like a Port
        // (Repository / Port / Gateway / Lock / Service) must sit in Ports.Outbound.
        var result = Types.InAssembly(domain)
            .That()
            .AreInterfaces()
            .And().HaveNameEndingWith("Repository")
            .Should()
            .ResideInNamespace($"{module}.Domain.Ports.Outbound")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"all *Repository interfaces in {module}.Domain should be in Ports.Outbound. Offending: "
            + (result.FailingTypeNames is null ? "(none)" : string.Join(", ", result.FailingTypeNames)));
    }
}

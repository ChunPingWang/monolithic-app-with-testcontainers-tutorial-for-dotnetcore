using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

public class DomainPurityTests
{
    [Fact]
    public void Product_Domain_must_not_reference_EFCore_or_MediatR_or_AspNetCore()
    {
        var result = Types.InAssembly(ModuleAssemblies.ProductDomain)
            .Should()
            .NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            FormatFailures("Product.Domain", result));
    }

    [Fact]
    public void Payment_Domain_must_not_reference_EFCore_or_MediatR_or_AspNetCore()
    {
        var result = Types.InAssembly(ModuleAssemblies.PaymentDomain)
            .Should()
            .NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            FormatFailures("Payment.Domain", result));
    }

    [Fact]
    public void Inventory_Domain_must_not_reference_EFCore_or_MediatR_or_AspNetCore()
    {
        var result = Types.InAssembly(ModuleAssemblies.InventoryDomain)
            .Should()
            .NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            FormatFailures("Inventory.Domain", result));
    }

    private static string FormatFailures(string layer, NetArchTest.Rules.TestResult result)
    {
        var failing = result.FailingTypeNames is null
            ? "(none)"
            : string.Join(", ", result.FailingTypeNames);
        return $"{layer} has forbidden dependencies. Offending types: {failing}";
    }
}

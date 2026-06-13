using FluentAssertions;
using Product.Domain.Model;
using Product.Domain.Services;
using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.ValueObjects;

namespace Product.Domain.Tests;

public class PricingServiceTests
{
    private readonly PricingService _pricing = new();

    [Fact]
    public void CalculateOrderTotal_sums_all_lines()
    {
        var lines = new List<OrderLine>
        {
            new(ProductId.New(), 2, new Money(50m, "TWD")),
            new(ProductId.New(), 3, new Money(20m, "TWD")),
        };

        var total = _pricing.CalculateOrderTotal(lines);

        total.Should().Be(new Money(160m, "TWD"));
    }

    [Fact]
    public void ApplyDiscount_within_range_applies_correctly()
    {
        var result = _pricing.ApplyDiscount(new Money(100m, "TWD"), 25);
        result.Should().Be(new Money(75m, "TWD"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void ApplyDiscount_out_of_range_throws(decimal pct)
    {
        var act = () => _pricing.ApplyDiscount(new Money(100m, "TWD"), pct);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void CalculateOrderTotal_with_no_lines_throws()
    {
        var act = () => _pricing.CalculateOrderTotal([]);
        act.Should().Throw<DomainException>();
    }
}

using FluentAssertions;
using Inventory.Domain.Model;
using Inventory.Domain.Services;
using SharedKernel.Domain.Exceptions;

namespace Inventory.Domain.Tests;

public class StockAggregateTests
{
    private static readonly ProductRef Sku = new(Guid.NewGuid());

    [Fact]
    public void Open_with_negative_initial_throws()
    {
        var act = () => Stock.Open(Sku, -1);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Deduct_within_available_succeeds()
    {
        var stock = Stock.Open(Sku, 10);
        stock.Deduct(3);
        stock.Available.Should().Be(7);
    }

    [Fact]
    public void Deduct_more_than_available_throws()
    {
        var stock = Stock.Open(Sku, 5);
        var act = () => stock.Deduct(6);
        act.Should().Throw<DomainException>().WithMessage("*Insufficient*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Deduct_non_positive_throws(int qty)
    {
        var stock = Stock.Open(Sku, 10);
        var act = () => stock.Deduct(qty);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Reserve_moves_quantity_from_available_to_reserved()
    {
        var stock = Stock.Open(Sku, 10);
        stock.Reserve(4);
        stock.Available.Should().Be(6);
        stock.Reserved.Should().Be(4);
        stock.TotalOnHand.Should().Be(10);
    }

    [Fact]
    public void Replenish_increases_available()
    {
        var stock = Stock.Open(Sku, 5);
        stock.Replenish(8);
        stock.Available.Should().Be(13);
    }

    [Fact]
    public void ReleaseReservation_moves_quantity_back_to_available()
    {
        var stock = Stock.Open(Sku, 10);
        stock.Reserve(4);
        stock.ReleaseReservation(2);
        stock.Available.Should().Be(8);
        stock.Reserved.Should().Be(2);
    }

    [Fact]
    public void StockAllocationService_allocate_routes_through_deduct()
    {
        var stock = Stock.Open(Sku, 10);
        var allocator = new StockAllocationService();
        allocator.Allocate(stock, 3);
        stock.Available.Should().Be(7);
    }
}

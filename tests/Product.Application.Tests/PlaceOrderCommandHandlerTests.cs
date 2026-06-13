using FluentAssertions;
using NSubstitute;
using Product.Application.Commands;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;
using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;

namespace Product.Application.Tests;

public class PlaceOrderCommandHandlerTests
{
    private readonly IOrderWriteRepository _orderRepo = Substitute.For<IOrderWriteRepository>();
    private readonly IProductWriteRepository _productRepo = Substitute.For<IProductWriteRepository>();
    private readonly IOutboxDispatcher _dispatcher = Substitute.For<IOutboxDispatcher>();
    private readonly PlaceOrderCommandHandler _handler;

    public PlaceOrderCommandHandlerTests()
    {
        _handler = new PlaceOrderCommandHandler(_orderRepo, _productRepo, _dispatcher);
    }

    [Fact]
    public async Task Handle_persists_order_and_invokes_outbox_dispatch()
    {
        var productGuid = Guid.NewGuid();
        var product = Product.Domain.Model.Product.Create("SKU-1", "Item", "", new Money(15m, "TWD"));
        _productRepo.GetAsync(Arg.Any<ProductId>(), Arg.Any<CancellationToken>())
            .Returns(product);

        var command = new PlaceOrderCommand(
            BuyerId: Guid.NewGuid(),
            Lines: [new PlaceOrderLine(productGuid, 2)]);

        var orderId = await _handler.Handle(command, CancellationToken.None);

        orderId.Should().NotBeEmpty();
        // The handler now relies on the EF SaveChangesInterceptor to translate the
        // OrderCreated domain event into an outbox row, then explicitly drains the
        // outbox to deliver it inline.
        await _orderRepo.Received(1).AddAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>());
        await _orderRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _dispatcher.Received(1).DispatchPendingAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_with_unknown_product_throws_DomainException()
    {
        _productRepo.GetAsync(Arg.Any<ProductId>(), Arg.Any<CancellationToken>())
            .Returns((Product.Domain.Model.Product?)null);

        var command = new PlaceOrderCommand(
            BuyerId: Guid.NewGuid(),
            Lines: [new PlaceOrderLine(Guid.NewGuid(), 1)]);

        var act = async () => await _handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<DomainException>().WithMessage("*not found*");
    }
}

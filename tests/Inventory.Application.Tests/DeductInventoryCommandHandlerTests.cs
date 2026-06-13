using FluentAssertions;
using Inventory.Application.Commands;
using Inventory.Domain.Model;
using Inventory.Domain.Ports.Outbound;
using Inventory.Domain.Services;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharedKernel.Contracts.Events;

namespace Inventory.Application.Tests;

public class DeductInventoryCommandHandlerTests
{
    private readonly IStockWriteRepository _repo = Substitute.For<IStockWriteRepository>();
    private readonly IDistributedLock _lock = Substitute.For<IDistributedLock>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly DeductInventoryCommandHandler _handler;

    public DeductInventoryCommandHandlerTests()
    {
        var handle = Substitute.For<IDistributedLockHandle>();
        _lock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(handle);

        _handler = new DeductInventoryCommandHandler(
            _repo, _lock, new StockAllocationService(), _publisher,
            NullLogger<DeductInventoryCommandHandler>.Instance);
    }

    [Fact]
    public async Task Successful_deduction_publishes_InventoryDeducted()
    {
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var stock = Stock.Open(new ProductRef(productId), 10);
        _repo.GetByProductAsync(Arg.Any<ProductRef>(), Arg.Any<CancellationToken>())
            .Returns(stock);

        var command = new DeductInventoryCommand(orderId, Guid.NewGuid(), [new DeductInventoryItem(productId, 4)]);
        var ok = await _handler.Handle(command, CancellationToken.None);

        ok.Should().BeTrue();
        stock.Available.Should().Be(6);
        await _publisher.Received(1).Publish(
            Arg.Is<InventoryDeductedEvent>(e =>
                e.OrderId == orderId &&
                e.Items.Count == 1 &&
                e.Items[0].DeductedQuantity == 4),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Insufficient_stock_publishes_InventoryDeductionFailed_and_returns_false()
    {
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var stock = Stock.Open(new ProductRef(productId), 1);
        _repo.GetByProductAsync(Arg.Any<ProductRef>(), Arg.Any<CancellationToken>())
            .Returns(stock);

        var command = new DeductInventoryCommand(orderId, Guid.NewGuid(), [new DeductInventoryItem(productId, 5)]);
        var ok = await _handler.Handle(command, CancellationToken.None);

        ok.Should().BeFalse();
        await _publisher.Received(1).Publish(
            Arg.Is<InventoryDeductionFailedEvent>(e =>
                e.OrderId == orderId &&
                e.ProductId == productId &&
                e.Available == 1),
            Arg.Any<CancellationToken>());
        await _publisher.DidNotReceive().Publish(Arg.Any<InventoryDeductedEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failure_to_acquire_lock_publishes_failure_with_reason()
    {
        var orderId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        _lock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((IDistributedLockHandle?)null);

        var command = new DeductInventoryCommand(orderId, Guid.NewGuid(), [new DeductInventoryItem(productId, 1)]);
        var ok = await _handler.Handle(command, CancellationToken.None);

        ok.Should().BeFalse();
        await _publisher.Received(1).Publish(
            Arg.Is<InventoryDeductionFailedEvent>(e =>
                e.OrderId == orderId &&
                e.Reason == "lock contention"),
            Arg.Any<CancellationToken>());
    }
}

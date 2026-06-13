using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Payment.Application.Commands;
using Payment.Application.EventHandlers;
using SharedKernel.Contracts.Events;

namespace Payment.Application.Tests;

public class OrderCreatedHandlerTests
{
    [Fact]
    public async Task Receiving_OrderCreated_dispatches_ProcessPaymentCommand_with_deterministic_idempotency_key()
    {
        var sender = Substitute.For<ISender>();
        var handler = new OrderCreatedHandler(sender, NullLogger<OrderCreatedHandler>.Instance);

        var orderId = Guid.NewGuid();
        var lines = new[] { new OrderLineItem(Guid.NewGuid(), 2, 60m) };
        var evt = new OrderCreatedEvent(orderId, Guid.NewGuid(), 120m, "TWD", lines);

        await handler.Handle(evt, CancellationToken.None);

        await sender.Received(1).Send(
            Arg.Is<ProcessPaymentCommand>(c =>
                c.OrderId == orderId &&
                c.Amount == 120m &&
                c.Currency == "TWD" &&
                c.IdempotencyKey == $"order:{orderId}:event:{evt.EventId}" &&
                c.Lines.Count == 1),
            Arg.Any<CancellationToken>());
    }
}

using MediatR;
using Microsoft.Extensions.Logging;
using Payment.Application.Commands;
using SharedKernel.Contracts.Events;

namespace Payment.Application.EventHandlers;

public sealed class OrderCreatedHandler : INotificationHandler<OrderCreatedEvent>
{
    private readonly ISender _sender;
    private readonly ILogger<OrderCreatedHandler> _logger;

    public OrderCreatedHandler(ISender sender, ILogger<OrderCreatedHandler> logger)
    {
        _sender = sender;
        _logger = logger;
    }

    public async Task Handle(OrderCreatedEvent notification, CancellationToken ct)
    {
        _logger.LogInformation("Processing payment for order {OrderId}, total {Total} {Currency}",
            notification.OrderId, notification.TotalAmount, notification.Currency);

        // Idempotency key derived deterministically from event id so retries don't double-charge
        var idempotencyKey = $"order:{notification.OrderId}:event:{notification.EventId}";

        await _sender.Send(new ProcessPaymentCommand(
            notification.OrderId,
            notification.TotalAmount,
            notification.Currency,
            idempotencyKey,
            notification.Lines), ct);
    }
}

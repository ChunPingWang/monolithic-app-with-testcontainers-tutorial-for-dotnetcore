using Inventory.Application.Commands;
using MediatR;
using Microsoft.Extensions.Logging;
using SharedKernel.Contracts.Events;

namespace Inventory.Application.EventHandlers;

public sealed class PaymentCompletedHandler : INotificationHandler<PaymentCompletedEvent>
{
    private readonly ISender _sender;
    private readonly ILogger<PaymentCompletedHandler> _logger;

    public PaymentCompletedHandler(ISender sender, ILogger<PaymentCompletedHandler> logger)
    {
        _sender = sender;
        _logger = logger;
    }

    public async Task Handle(PaymentCompletedEvent notification, CancellationToken ct)
    {
        if (notification.Lines.Count == 0)
        {
            _logger.LogWarning("PaymentCompletedEvent for order {OrderId} carried no items",
                notification.OrderId);
            return;
        }

        var deductItems = notification.Lines
            .Select(l => new DeductInventoryItem(l.ProductId, l.Quantity))
            .ToList();

        await _sender.Send(
            new DeductInventoryCommand(notification.OrderId, notification.PaymentId, deductItems), ct);
    }
}

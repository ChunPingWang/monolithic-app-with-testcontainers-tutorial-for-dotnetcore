using MediatR;
using Microsoft.Extensions.Logging;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;

namespace Product.Application.EventHandlers;

public sealed class InventoryDeductedHandler : INotificationHandler<InventoryDeductedEvent>
{
    private readonly IOrderWriteRepository _orderRepo;
    private readonly ICachePort _cache;
    private readonly ILogger<InventoryDeductedHandler> _logger;

    public InventoryDeductedHandler(
        IOrderWriteRepository orderRepo,
        ICachePort cache,
        ILogger<InventoryDeductedHandler> logger)
    {
        _orderRepo = orderRepo;
        _cache = cache;
        _logger = logger;
    }

    public async Task Handle(InventoryDeductedEvent notification, CancellationToken ct)
    {
        var order = await _orderRepo.GetAsync(new OrderId(notification.OrderId), ct);
        if (order is null)
        {
            _logger.LogWarning("Order {OrderId} not found while handling InventoryDeductedEvent",
                notification.OrderId);
            return;
        }

        // Inventory deduction is the final fulfillment step: both payment + stock have succeeded.
        // Transition Created → Paid → Completed in one shot so the order ends in the right state
        // regardless of the order in which sibling notification handlers ran.
        if (order.Status is OrderStatus.Created)
            order.MarkPaid(new PaymentId(notification.PaymentId));

        if (order.Status is OrderStatus.Paid)
            order.Complete();

        await _orderRepo.SaveChangesAsync(ct);

        foreach (var item in notification.Items)
            await _cache.RemoveAsync($"product:detail:{item.ProductId}", ct);
    }
}

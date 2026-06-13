using Product.Domain.Events;
using Product.Domain.Model;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;

namespace Product.Application.EventMappers;

/// Product module's strategy: only OrderCreated needs to leave the module —
/// the OrderPaid / OrderCompleted / OrderCancelled events are purely internal
/// bookkeeping (the Order's status field is persisted directly).
public sealed class OrderDomainEventMapper : IDomainEventMapper
{
    public IntegrationEvent? Map(IDomainEvent domainEvent) => domainEvent switch
    {
        OrderEvent.OrderCreated created => new OrderCreatedEvent(
            OrderId: created.Id.Value,
            BuyerId: created.BuyerId.Value,
            TotalAmount: created.Total.Amount,
            Currency: created.Total.Currency,
            Lines: created.Lines
                .Select(l => new OrderLineItem(l.ProductId.Value, l.Quantity, l.UnitPrice.Amount))
                .ToList()),

        OrderEvent.OrderPaid _ => null,        // internal — Status field reflects this
        OrderEvent.OrderCompleted _ => null,   // internal
        OrderEvent.OrderCancelled _ => null,   // internal

        _ => null,
    };
}

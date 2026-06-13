using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;
using Product.Domain.Model;

namespace Product.Domain.Events;

public abstract record OrderEvent(DateTime OccurredOn) : IDomainEvent
{
    protected OrderEvent() : this(DateTime.UtcNow) { }

    public sealed record OrderCreated(
        OrderId Id,
        BuyerId BuyerId,
        IReadOnlyList<OrderLine> Lines,
        Money Total) : OrderEvent;

    public sealed record OrderPaid(OrderId Id, PaymentId PaymentId) : OrderEvent;
    public sealed record OrderCompleted(OrderId Id) : OrderEvent;
    public sealed record OrderCancelled(OrderId Id, string Reason) : OrderEvent;
}

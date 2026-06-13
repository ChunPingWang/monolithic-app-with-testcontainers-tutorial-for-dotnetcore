namespace SharedKernel.Contracts.Events;

public sealed record OrderCreatedEvent(
    Guid OrderId,
    Guid BuyerId,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<OrderLineItem> Lines) : IntegrationEvent;

public sealed record OrderLineItem(Guid ProductId, int Quantity, decimal UnitPrice);

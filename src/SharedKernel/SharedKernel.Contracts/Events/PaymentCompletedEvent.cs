namespace SharedKernel.Contracts.Events;

public sealed record PaymentCompletedEvent(
    Guid OrderId,
    Guid PaymentId,
    decimal Amount,
    string Currency,
    string ReceiptUrl,
    IReadOnlyList<OrderLineItem> Lines) : IntegrationEvent;

public sealed record PaymentFailedEvent(
    Guid OrderId,
    string Reason) : IntegrationEvent;

namespace SharedKernel.Contracts.Events;

public sealed record InventoryDeductedEvent(
    Guid OrderId,
    Guid PaymentId,
    IReadOnlyList<DeductedItem> Items) : IntegrationEvent;

public sealed record DeductedItem(Guid ProductId, int DeductedQuantity);

public sealed record InventoryDeductionFailedEvent(
    Guid OrderId,
    Guid ProductId,
    int Requested,
    int Available,
    string Reason) : IntegrationEvent;

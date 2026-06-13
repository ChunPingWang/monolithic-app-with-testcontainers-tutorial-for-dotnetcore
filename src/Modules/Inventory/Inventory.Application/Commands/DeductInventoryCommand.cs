using MediatR;

namespace Inventory.Application.Commands;

public sealed record DeductInventoryItem(Guid ProductId, int Quantity);

public sealed record DeductInventoryCommand(
    Guid OrderId,
    Guid PaymentId,
    IReadOnlyList<DeductInventoryItem> Items) : IRequest<bool>;

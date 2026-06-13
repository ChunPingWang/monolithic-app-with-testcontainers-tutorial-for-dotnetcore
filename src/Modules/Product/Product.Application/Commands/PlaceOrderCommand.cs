using MediatR;

namespace Product.Application.Commands;

public sealed record PlaceOrderLine(Guid ProductId, int Quantity);

public sealed record PlaceOrderCommand(
    Guid BuyerId,
    IReadOnlyList<PlaceOrderLine> Lines) : IRequest<Guid>;

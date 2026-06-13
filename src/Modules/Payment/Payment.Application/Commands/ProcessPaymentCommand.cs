using MediatR;
using SharedKernel.Contracts.Events;

namespace Payment.Application.Commands;

public sealed record ProcessPaymentCommand(
    Guid OrderId,
    decimal Amount,
    string Currency,
    string IdempotencyKey,
    IReadOnlyList<OrderLineItem> Lines) : IRequest<Guid>;

using MediatR;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;
using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.Interfaces;

namespace Product.Application.Commands;

public sealed class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, Guid>
{
    private readonly IOrderWriteRepository _orderRepo;
    private readonly IProductWriteRepository _productRepo;
    private readonly IOutboxDispatcher _outboxDispatcher;

    public PlaceOrderCommandHandler(
        IOrderWriteRepository orderRepo,
        IProductWriteRepository productRepo,
        IOutboxDispatcher outboxDispatcher)
    {
        _orderRepo = orderRepo;
        _productRepo = productRepo;
        _outboxDispatcher = outboxDispatcher;
    }

    public async Task<Guid> Handle(PlaceOrderCommand command, CancellationToken ct)
    {
        var lines = new List<OrderLine>(command.Lines.Count);
        foreach (var input in command.Lines)
        {
            var product = await _productRepo.GetAsync(new ProductId(input.ProductId), ct)
                ?? throw new DomainException($"Product {input.ProductId} not found.");

            lines.Add(new OrderLine(product.Id, input.Quantity, product.Price));
        }

        var order = Order.Create(new BuyerId(command.BuyerId), lines);
        await _orderRepo.AddAsync(order, ct);

        // SaveChanges triggers the EF SaveChangesInterceptor → DomainEventCollector →
        // IOutbox.Enqueue in the same transaction. The aggregate's domain events are
        // cleared as part of collection so no manual cleanup is needed here.
        await _orderRepo.SaveChangesAsync(ct);

        // Drain the outbox inline so in-process subscribers (Payment.OrderCreatedHandler,
        // Inventory.OrderCreatedHandler) run before the HTTP response returns. Any rows
        // still pending after this call become the background OutboxProcessor's problem.
        await _outboxDispatcher.DispatchPendingAsync(ct);

        return order.Id.Value;
    }
}

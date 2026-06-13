using Inventory.Domain.Model;
using Inventory.Domain.Ports.Outbound;
using Inventory.Domain.Services;
using MediatR;
using Microsoft.Extensions.Logging;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Exceptions;

namespace Inventory.Application.Commands;

public sealed class DeductInventoryCommandHandler : IRequestHandler<DeductInventoryCommand, bool>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(2);

    private readonly IStockWriteRepository _repo;
    private readonly IDistributedLock _lock;
    private readonly StockAllocationService _allocation;
    private readonly IPublisher _publisher;
    private readonly ILogger<DeductInventoryCommandHandler> _logger;

    public DeductInventoryCommandHandler(
        IStockWriteRepository repo,
        IDistributedLock @lock,
        StockAllocationService allocation,
        IPublisher publisher,
        ILogger<DeductInventoryCommandHandler> logger)
    {
        _repo = repo;
        _lock = @lock;
        _allocation = allocation;
        _publisher = publisher;
        _logger = logger;
    }

    public async Task<bool> Handle(DeductInventoryCommand command, CancellationToken ct)
    {
        // Acquire one lock per product. Sort to prevent deadlock under concurrency.
        var ordered = command.Items.OrderBy(i => i.ProductId).ToList();
        var handles = new List<IDistributedLockHandle>();
        try
        {
            foreach (var item in ordered)
            {
                var handle = await _lock.AcquireAsync($"stock:{item.ProductId}", LockTtl, LockWait, ct);
                if (handle is null)
                {
                    _logger.LogWarning("Failed to acquire lock for product {ProductId}", item.ProductId);
                    await _publisher.Publish(new InventoryDeductionFailedEvent(
                        command.OrderId, item.ProductId, item.Quantity, -1,
                        "lock contention"), ct);
                    return false;
                }
                handles.Add(handle);
            }

            var deducted = new List<DeductedItem>();
            foreach (var item in ordered)
            {
                var stock = await _repo.GetByProductAsync(new ProductRef(item.ProductId), ct);
                if (stock is null)
                {
                    await _publisher.Publish(new InventoryDeductionFailedEvent(
                        command.OrderId, item.ProductId, item.Quantity, 0,
                        "stock record not found"), ct);
                    return false;
                }

                try
                {
                    _allocation.Allocate(stock, item.Quantity);
                }
                catch (DomainException ex)
                {
                    await _publisher.Publish(new InventoryDeductionFailedEvent(
                        command.OrderId, item.ProductId, item.Quantity, stock.Available, ex.Message), ct);
                    return false;
                }

                deducted.Add(new DeductedItem(item.ProductId, item.Quantity));
            }

            await _repo.SaveChangesAsync(ct);
            await _publisher.Publish(new InventoryDeductedEvent(command.OrderId, command.PaymentId, deducted), ct);
            return true;
        }
        finally
        {
            foreach (var h in handles)
                await h.DisposeAsync();
        }
    }
}

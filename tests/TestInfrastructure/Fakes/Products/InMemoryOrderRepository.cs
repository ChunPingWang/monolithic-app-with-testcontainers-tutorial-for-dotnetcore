using System.Collections.Concurrent;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;

namespace TestInfrastructure.Fakes.Products;

/// In-memory mirror of EfOrderRepository. SaveChangesAsync routes accumulated aggregate
/// domain events through the same DomainEventCollector + IOutbox pair the real EF
/// SaveChangesInterceptor uses, so the test path exercises the canonical outbox flow
/// rather than a parallel "manually-publish" shortcut.
public sealed class InMemoryOrderRepository : IOrderWriteRepository
{
    private readonly ConcurrentDictionary<OrderId, Order> _orders = new();
    private DomainEventCollector? _collector;
    private IOutbox? _outbox;

    /// Called by the test fixture after the host's service provider is available,
    /// so SaveChangesAsync can drain domain events through the real collector + outbox
    /// instead of being a no-op.
    public void WireDomainEventDispatch(DomainEventCollector collector, IOutbox outbox)
    {
        _collector = collector;
        _outbox = outbox;
    }

    public Task<Order?> GetAsync(OrderId id, CancellationToken ct = default) =>
        Task.FromResult(_orders.TryGetValue(id, out var o) ? o : null);

    public Task AddAsync(Order order, CancellationToken ct = default)
    {
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        if (_collector is not null && _outbox is not null)
            _collector.Collect(_orders.Values, _outbox);
        return Task.CompletedTask;
    }

    public IReadOnlyList<Order> Snapshot() => _orders.Values.ToList();
}

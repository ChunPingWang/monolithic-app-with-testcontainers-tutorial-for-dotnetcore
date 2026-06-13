using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;

namespace Product.Infrastructure.Persistence;

/// EF Core hook that turns aggregate-raised Domain Events into Integration Events
/// and writes them to the outbox in the SAME transaction as the aggregate change.
/// Invoked by EF in `SavingChangesAsync` BEFORE the transaction commits — failure
/// to write the outbox row rolls back the aggregate change too, which is exactly
/// what we want: an aggregate mutation that produced an event must never reach the
/// database without a matching outbox row.
public sealed class DomainEventDispatchInterceptor : SaveChangesInterceptor
{
    private readonly DomainEventCollector _collector;
    private readonly ProductOutbox _outbox;

    public DomainEventDispatchInterceptor(DomainEventCollector collector, ProductOutbox outbox)
    {
        _collector = collector;
        _outbox = outbox;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is null) return new(result);

        var aggregates = eventData.Context.ChangeTracker
            .Entries<IAggregateRoot>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .Select(e => e.Entity)
            .ToList();

        if (aggregates.Count > 0)
            _collector.Collect(aggregates, _outbox);

        return new(result);
    }
}

using System.Text.Json;
using SharedKernel.Domain.Interfaces;

namespace SharedKernel.Contracts.Events;

/// Shared collection logic invoked by:
///   - EF Core `SaveChangesInterceptor` against tracked entities, OR
///   - in-memory test repositories against their tracked aggregate list.
/// Drains domain events off each aggregate, maps them to integration events via the
/// registered mappers, and serializes them into the outbox. The aggregate's event
/// list is cleared so a re-save of the same aggregate won't re-emit the same events.
public sealed class DomainEventCollector
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly IEnumerable<IDomainEventMapper> _mappers;

    public DomainEventCollector(IEnumerable<IDomainEventMapper> mappers)
    {
        _mappers = mappers;
    }

    public void Collect(IEnumerable<IAggregateRoot> aggregates, IOutbox outbox)
    {
        foreach (var aggregate in aggregates)
        {
            if (aggregate.DomainEvents.Count == 0) continue;

            foreach (var domainEvent in aggregate.DomainEvents)
            {
                var integrationEvent = TryMap(domainEvent);
                if (integrationEvent is null) continue;
                outbox.Enqueue(
                    integrationEvent.GetType().Name,
                    JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonOpts));
            }

            aggregate.ClearDomainEvents();
        }
    }

    private IntegrationEvent? TryMap(IDomainEvent domainEvent)
    {
        foreach (var mapper in _mappers)
        {
            var mapped = mapper.Map(domainEvent);
            if (mapped is not null) return mapped;
        }
        return null;
    }
}

using SharedKernel.Domain.Interfaces;

namespace SharedKernel.Contracts.Events;

/// Per-module strategy that translates an internal Domain Event raised by an Aggregate
/// into a cross-module Integration Event. Returning null means "this domain event has
/// no external visibility — keep it internal" so a module can use domain events purely
/// for in-aggregate bookkeeping without leaking them to siblings.
public interface IDomainEventMapper
{
    IntegrationEvent? Map(IDomainEvent domainEvent);
}

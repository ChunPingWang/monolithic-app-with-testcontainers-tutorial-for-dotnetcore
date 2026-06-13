using MediatR;

namespace SharedKernel.Contracts.Events;

public abstract record IntegrationEvent(Guid EventId, DateTime OccurredOn) : INotification
{
    protected IntegrationEvent() : this(Guid.NewGuid(), DateTime.UtcNow) { }
}

using System.Text.Json;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;

namespace Payment.Infrastructure.Persistence;

/// Producer side of the outbox. Called by command handlers BEFORE SaveChanges so that
/// the OutboxMessage row commits atomically with the aggregate change that produced it.
public sealed class PaymentOutbox : IOutbox
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly PaymentDbContext _db;

    public PaymentOutbox(PaymentDbContext db) { _db = db; }

    public void Enqueue(string eventType, string payload)
    {
        _db.Outbox.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            Payload = payload,
            CreatedAt = DateTime.UtcNow,
        });
    }

    public void Enqueue(IntegrationEvent integrationEvent)
    {
        var payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonOpts);
        Enqueue(integrationEvent.GetType().Name, payload);
    }
}

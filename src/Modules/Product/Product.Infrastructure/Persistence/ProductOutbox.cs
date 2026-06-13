using SharedKernel.Domain.Interfaces;

namespace Product.Infrastructure.Persistence;

public sealed class ProductOutbox : IOutbox
{
    private readonly ProductDbContext _db;
    public ProductOutbox(ProductDbContext db) { _db = db; }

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
}

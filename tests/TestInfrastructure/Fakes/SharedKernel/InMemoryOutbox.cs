using System.Collections.Concurrent;
using System.Text.Json;
using MediatR;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;

namespace TestInfrastructure.Fakes.SharedKernel;

/// In-memory pair: producer enqueues into a thread-safe list; dispatcher publishes
/// pending rows via MediatR and marks them processed. Mirrors the real EF-backed
/// pair (PaymentOutbox + PaymentOutboxDispatcher) so the test fake exercises the
/// same handler code path as production.
public sealed class InMemoryOutbox : IOutbox, IOutboxDispatcher
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentQueue<Row> _rows = new();
    private readonly IPublisher _publisher;

    public InMemoryOutbox(IPublisher publisher) { _publisher = publisher; }

    public void Enqueue(string eventType, string payload)
    {
        _rows.Enqueue(new Row(eventType, payload));
    }

    public async Task DispatchPendingAsync(CancellationToken ct = default)
    {
        while (_rows.TryDequeue(out var row))
        {
            var notification = Deserialize(row);
            if (notification is null) continue;
            await _publisher.Publish(notification, ct);
        }
    }

    public int PendingCount => _rows.Count;

    private static IntegrationEvent? Deserialize(Row r) => r.EventType switch
    {
        nameof(PaymentCompletedEvent) => JsonSerializer.Deserialize<PaymentCompletedEvent>(r.Payload, JsonOpts),
        nameof(PaymentFailedEvent) => JsonSerializer.Deserialize<PaymentFailedEvent>(r.Payload, JsonOpts),
        nameof(OrderCreatedEvent) => JsonSerializer.Deserialize<OrderCreatedEvent>(r.Payload, JsonOpts),
        nameof(InventoryDeductedEvent) => JsonSerializer.Deserialize<InventoryDeductedEvent>(r.Payload, JsonOpts),
        nameof(InventoryDeductionFailedEvent) => JsonSerializer.Deserialize<InventoryDeductionFailedEvent>(r.Payload, JsonOpts),
        _ => null,
    };

    private sealed record Row(string EventType, string Payload);
}

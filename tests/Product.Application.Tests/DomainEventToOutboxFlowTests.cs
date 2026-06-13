using System.Text.Json;
using FluentAssertions;
using Product.Application.EventMappers;
using Product.Domain.Model;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;

namespace Product.Application.Tests;

/// Exercises the canonical DDD + Outbox handshake without any infrastructure:
///   1. Aggregate.Create() raises an internal Domain Event onto the aggregate.
///   2. DomainEventCollector translates it through the per-module mapper into an
///      Integration Event and enqueues to IOutbox.
///   3. The aggregate's event list is cleared so re-saving does not re-emit.
/// This is the contract the EF SaveChangesInterceptor implements against
/// ChangeTracker entries; here we drive the collector directly.
public class DomainEventToOutboxFlowTests
{
    [Fact]
    public void Order_Create_raises_OrderCreated_domain_event_which_maps_to_OrderCreatedEvent_in_outbox()
    {
        var buyerId = new BuyerId(Guid.NewGuid());
        var productId = ProductId.New();
        var lines = new[] { new OrderLine(productId, 3, new Money(20m, "TWD")) };
        var order = Order.Create(buyerId, lines);

        // Sanity: the aggregate carries one internal domain event before SaveChanges
        order.DomainEvents.Should().HaveCount(1);
        order.DomainEvents[0].Should().BeOfType<Domain.Events.OrderEvent.OrderCreated>();

        // Wire collector + mapper + outbox the same way DI does
        var outbox = new CapturingOutbox();
        var collector = new DomainEventCollector(new[] { new OrderDomainEventMapper() });

        collector.Collect(new[] { order }, outbox);

        // Post-condition: aggregate is "drained", outbox now carries the integration event
        order.DomainEvents.Should().BeEmpty(
            "collection clears the aggregate so a subsequent SaveChanges doesn't re-emit");

        outbox.Rows.Should().ContainSingle();
        var row = outbox.Rows[0];
        row.EventType.Should().Be(nameof(OrderCreatedEvent));

        var deserialized = JsonSerializer.Deserialize<OrderCreatedEvent>(row.Payload,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        deserialized!.OrderId.Should().Be(order.Id.Value);
        deserialized.BuyerId.Should().Be(buyerId.Value);
        deserialized.TotalAmount.Should().Be(60m);
        deserialized.Currency.Should().Be("TWD");
        deserialized.Lines.Should().ContainSingle()
            .Which.ProductId.Should().Be(productId.Value);
    }

    [Fact]
    public void Internal_only_domain_events_are_dropped_by_the_mapper()
    {
        var order = Order.Create(
            new BuyerId(Guid.NewGuid()),
            new[] { new OrderLine(ProductId.New(), 1, new Money(10m, "TWD")) });

        // Move to Paid then drain — OrderCreated + OrderPaid sit in DomainEvents now
        order.MarkPaid(new PaymentId(Guid.NewGuid()));
        order.DomainEvents.Should().HaveCount(2);

        var outbox = new CapturingOutbox();
        var collector = new DomainEventCollector(new[] { new OrderDomainEventMapper() });
        collector.Collect(new[] { order }, outbox);

        // OrderPaid maps to null (internal only) — only OrderCreated escapes
        outbox.Rows.Should().ContainSingle()
            .Which.EventType.Should().Be(nameof(OrderCreatedEvent));
    }

    private sealed class CapturingOutbox : IOutbox
    {
        public List<(string EventType, string Payload)> Rows { get; } = new();
        public void Enqueue(string eventType, string payload) => Rows.Add((eventType, payload));
    }
}

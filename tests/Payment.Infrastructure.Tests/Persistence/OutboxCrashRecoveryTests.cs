using System.Text.Json;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Payment.Infrastructure.Persistence;
using SharedKernel.Contracts.Events;
using TestInfrastructure.Docker;
using Testcontainers.PostgreSql;

namespace Payment.Infrastructure.Tests.Persistence;

/// Validates the outbox contract end-to-end against a real PostgreSQL:
///   1. Enqueue writes a durable row.
///   2. DispatchPendingAsync publishes via IPublisher and stamps ProcessedAt.
///   3. A second dispatch is a no-op (rows already processed → no double-delivery).
///   4. A publish that throws does NOT mark the row processed → next dispatch retries.
/// Together these prove the at-least-once / idempotent-retry semantics that make
/// the outbox safer than a fire-and-forget Publish call.
public sealed class OutboxCrashRecoveryTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private PostgreSqlContainer? _pg;
    private PaymentDbContext? _db;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;
        _pg = new PostgreSqlBuilder().Build();
        await _pg.StartAsync();
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(_pg.GetConnectionString()).Options;
        _db = new PaymentDbContext(options);
        await _db.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_db is not null) await _db.DisposeAsync();
        if (_pg is not null) await _pg.DisposeAsync();
    }

    [DockerFact]
    public async Task Enqueue_then_dispatch_publishes_once_and_marks_processed()
    {
        var publisher = Substitute.For<IPublisher>();
        var outbox = new PaymentOutbox(_db!);
        var dispatcher = new PaymentOutboxDispatcher(_db!, publisher, NullLogger<PaymentOutboxDispatcher>.Instance);

        var evt = new PaymentCompletedEvent(Guid.NewGuid(), Guid.NewGuid(), 50m, "TWD", "http://r", []);
        outbox.Enqueue(evt);
        await _db!.SaveChangesAsync();

        await dispatcher.DispatchPendingAsync();

        await publisher.Received(1).Publish(
            Arg.Is<PaymentCompletedEvent>(p => p.OrderId == evt.OrderId), Arg.Any<CancellationToken>());

        // A second dispatch must NOT republish — the row is already marked processed
        await dispatcher.DispatchPendingAsync();
        await publisher.Received(1).Publish(
            Arg.Any<PaymentCompletedEvent>(), Arg.Any<CancellationToken>());

        var freshDb = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(_pg!.GetConnectionString()).Options);
        var row = await freshDb.Outbox.SingleAsync();
        row.ProcessedAt.Should().NotBeNull("row was successfully dispatched");
    }

    [DockerFact]
    public async Task Failed_publish_keeps_row_unprocessed_so_next_cycle_retries()
    {
        var publisher = Substitute.For<IPublisher>();
        var callCount = 0;
        publisher
            .When(p => p.Publish(Arg.Any<INotification>(), Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                callCount++;
                if (callCount == 1) throw new InvalidOperationException("transient broker outage");
            });

        var outbox = new PaymentOutbox(_db!);
        var dispatcher = new PaymentOutboxDispatcher(_db!, publisher, NullLogger<PaymentOutboxDispatcher>.Instance);

        outbox.Enqueue(new PaymentCompletedEvent(Guid.NewGuid(), Guid.NewGuid(), 50m, "TWD", "http://r", []));
        await _db!.SaveChangesAsync();

        // First cycle: publish throws → row attempts++ and stays unprocessed
        await dispatcher.DispatchPendingAsync();

        var freshDb1 = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(_pg!.GetConnectionString()).Options);
        var rowAfterFail = await freshDb1.Outbox.SingleAsync();
        rowAfterFail.ProcessedAt.Should().BeNull("publish failed → row must still be eligible for retry");
        rowAfterFail.Attempts.Should().Be(1);
        rowAfterFail.LastError.Should().Contain("transient broker outage");

        // Second cycle: publish succeeds → row marked processed
        await dispatcher.DispatchPendingAsync();

        var freshDb2 = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(_pg!.GetConnectionString()).Options);
        var rowAfterRecover = await freshDb2.Outbox.SingleAsync();
        rowAfterRecover.ProcessedAt.Should().NotBeNull(
            "second dispatch must recover the row that was held back by the first failure");
        callCount.Should().Be(2, "publish was attempted twice (failed once, then succeeded)");
    }
}

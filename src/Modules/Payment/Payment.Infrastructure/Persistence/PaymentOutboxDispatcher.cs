using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;

namespace Payment.Infrastructure.Persistence;

public sealed class PaymentOutboxDispatcher : IOutboxDispatcher
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private const int BatchSize = 50;

    private readonly PaymentDbContext _db;
    private readonly IPublisher _publisher;
    private readonly ILogger<PaymentOutboxDispatcher> _logger;

    public PaymentOutboxDispatcher(
        PaymentDbContext db,
        IPublisher publisher,
        ILogger<PaymentOutboxDispatcher> logger)
    {
        _db = db;
        _publisher = publisher;
        _logger = logger;
    }

    public async Task DispatchPendingAsync(CancellationToken ct = default)
    {
        var pending = await _db.Outbox
            .Where(m => m.ProcessedAt == null)
            .OrderBy(m => m.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (pending.Count == 0) return;

        foreach (var message in pending)
        {
            try
            {
                var notification = Deserialize(message);
                if (notification is null)
                {
                    _logger.LogWarning("Outbox message {Id} has unknown type {Type}", message.Id, message.EventType);
                    message.ProcessedAt = DateTime.UtcNow; // skip forever
                    continue;
                }
                await _publisher.Publish(notification, ct);
                message.ProcessedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                message.Attempts += 1;
                message.LastError = ex.Message;
                _logger.LogWarning(ex,
                    "Outbox message {Id} dispatch failed (attempt {Attempts})", message.Id, message.Attempts);
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private static IntegrationEvent? Deserialize(OutboxMessage m) => m.EventType switch
    {
        nameof(PaymentCompletedEvent) => JsonSerializer.Deserialize<PaymentCompletedEvent>(m.Payload, JsonOpts),
        nameof(PaymentFailedEvent) => JsonSerializer.Deserialize<PaymentFailedEvent>(m.Payload, JsonOpts),
        _ => null,
    };
}

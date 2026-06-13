using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using Payment.Domain.Model;
using Payment.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;
using SharedKernel.Domain.ValueObjects;

namespace Payment.Application.Commands;

public sealed class ProcessPaymentCommandHandler : IRequestHandler<ProcessPaymentCommand, Guid>
{
    private const string ReceiptBucket = "payment-receipts";
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly IPaymentWriteRepository _repo;
    private readonly IPaymentGateway _gateway;
    private readonly ISecretProvider _secrets;
    private readonly IObjectStorage _storage;
    private readonly IOutbox _outbox;
    private readonly IOutboxDispatcher _dispatcher;
    private readonly ILogger<ProcessPaymentCommandHandler> _logger;

    public ProcessPaymentCommandHandler(
        IPaymentWriteRepository repo,
        IPaymentGateway gateway,
        ISecretProvider secrets,
        IObjectStorage storage,
        IOutbox outbox,
        IOutboxDispatcher dispatcher,
        ILogger<ProcessPaymentCommandHandler> logger)
    {
        _repo = repo;
        _gateway = gateway;
        _secrets = secrets;
        _storage = storage;
        _outbox = outbox;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    public async Task<Guid> Handle(ProcessPaymentCommand command, CancellationToken ct)
    {
        // Idempotency: short-circuit if payment was already processed for this key
        var existing = await _repo.GetByIdempotencyKeyAsync(command.IdempotencyKey, ct);
        if (existing is not null)
        {
            _logger.LogInformation("Idempotent replay for key {Key}; returning existing payment {PaymentId}",
                command.IdempotencyKey, existing.Id.Value);
            return existing.Id.Value;
        }

        var payment = Payment.Domain.Model.Payment.Initiate(
            new OrderRef(command.OrderId),
            new Money(command.Amount, command.Currency),
            new IdempotencyKey(command.IdempotencyKey));

        await _repo.AddAsync(payment, ct);
        await _repo.SaveChangesAsync(ct);

        var apiKey = await _secrets.GetSecretAsync("payment-gateway/api-key", ct);
        var charge = await _gateway.ChargeAsync(new GatewayChargeRequest(
            payment.Id.Value, command.OrderId, command.Amount, command.Currency, apiKey), ct);

        IntegrationEvent integrationEvent;
        if (charge.Success)
        {
            var receiptKey = $"receipts/{payment.Id.Value}.txt";
            await using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                $"OrderId={command.OrderId}\nAmount={command.Amount} {command.Currency}\nProvider={charge.ProviderReference}\n")))
                await _storage.UploadAsync(ReceiptBucket, receiptKey, ms, "text/plain", ct);

            payment.MarkSucceeded(receiptKey);
            var receiptUrl = await _storage.GetPresignedUrlAsync(ReceiptBucket, receiptKey, TimeSpan.FromHours(24), ct);

            integrationEvent = new PaymentCompletedEvent(
                command.OrderId, payment.Id.Value, command.Amount, command.Currency, receiptUrl, command.Lines);
        }
        else
        {
            payment.MarkFailed(charge.FailureReason ?? "Gateway declined the charge");
            integrationEvent = new PaymentFailedEvent(
                command.OrderId,
                payment.Status switch { PaymentStatus.Failed f => f.Reason, _ => "Unknown" });
        }

        // Atomic: payment state change + outbox row commit in a single transaction.
        // If the host crashes here, the outbox row survives and the background
        // OutboxProcessor will retry the publish at next poll.
        _outbox.Enqueue(integrationEvent.GetType().Name,
            JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonOpts));
        await _repo.SaveChangesAsync(ct);

        // Inline dispatch — publish synchronously so in-process subscribers (Inventory,
        // Product) see the event immediately and the HTTP response reflects the full
        // chain. The dispatcher marks the row processed so the background processor
        // won't redeliver.
        await _dispatcher.DispatchPendingAsync(ct);

        return payment.Id.Value;
    }
}

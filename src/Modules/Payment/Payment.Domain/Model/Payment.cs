using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;

namespace Payment.Domain.Model;

public sealed class Payment : IAggregateRoot
{
    public PaymentId Id { get; private set; }
    public OrderRef OrderId { get; private set; }
    public Money Amount { get; private set; } = null!;
    public string IdempotencyKey { get; private set; } = null!;

    public string StatusType { get; private set; } = nameof(PaymentStatus.Pending);
    public DateTime StatusAt { get; private set; }
    public string? StatusReason { get; private set; }
    public string? ReceiptObjectKey { get; private set; }

    public PaymentStatus Status => StatusType switch
    {
        nameof(PaymentStatus.Pending) => new PaymentStatus.Pending(StatusAt),
        nameof(PaymentStatus.Succeeded) => new PaymentStatus.Succeeded(StatusAt, ReceiptObjectKey ?? string.Empty),
        nameof(PaymentStatus.Failed) => new PaymentStatus.Failed(StatusAt, StatusReason ?? string.Empty),
        _ => throw new DomainException($"Unknown payment status type: {StatusType}"),
    };

    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;
    public void ClearDomainEvents() => _domainEvents.Clear();

    private Payment() { }

    public static Payment Initiate(OrderRef orderId, Money amount, IdempotencyKey key)
    {
        if (amount.Amount <= 0)
            throw new DomainException("Payment amount must be positive.");
        if (string.IsNullOrWhiteSpace(key.Value))
            throw new DomainException("Idempotency key is required.");

        return new Payment
        {
            Id = PaymentId.New(),
            OrderId = orderId,
            Amount = amount,
            IdempotencyKey = key.Value,
            StatusType = nameof(PaymentStatus.Pending),
            StatusAt = DateTime.UtcNow,
        };
    }

    public void MarkSucceeded(string receiptObjectKey)
    {
        if (StatusType != nameof(PaymentStatus.Pending))
            throw new DomainException(
                $"Only PENDING payments can succeed (current: {StatusType}).");

        StatusType = nameof(PaymentStatus.Succeeded);
        StatusAt = DateTime.UtcNow;
        ReceiptObjectKey = receiptObjectKey;
    }

    public void MarkFailed(string reason)
    {
        if (StatusType != nameof(PaymentStatus.Pending))
            throw new DomainException(
                $"Only PENDING payments can fail (current: {StatusType}).");

        StatusType = nameof(PaymentStatus.Failed);
        StatusAt = DateTime.UtcNow;
        StatusReason = reason;
    }
}

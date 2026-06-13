using Product.Domain.Events;
using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;

namespace Product.Domain.Model;

public sealed class Order : IAggregateRoot
{
    private readonly List<OrderLine> _lines = [];
    private readonly List<IDomainEvent> _domainEvents = [];

    public OrderId Id { get; private set; }
    public BuyerId BuyerId { get; private set; }
    public Money TotalAmount { get; private set; } = null!;
    public IReadOnlyList<OrderLine> Lines => _lines;
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    // ── EF-mapped status fields (persistence-friendly) ──
    public string StatusType { get; private set; } = nameof(OrderStatus.Created);
    public DateTime StatusAt { get; private set; }
    public Guid? PaymentIdValue { get; private set; }
    public string? StatusReason { get; private set; }

    public OrderStatus Status => StatusType switch
    {
        nameof(OrderStatus.Created) => new OrderStatus.Created(StatusAt),
        nameof(OrderStatus.Paid) when PaymentIdValue is { } pid => new OrderStatus.Paid(StatusAt, new PaymentId(pid)),
        nameof(OrderStatus.Completed) => new OrderStatus.Completed(StatusAt),
        nameof(OrderStatus.Cancelled) => new OrderStatus.Cancelled(StatusAt, StatusReason ?? string.Empty),
        nameof(OrderStatus.Refunded) => new OrderStatus.Refunded(StatusAt, StatusReason ?? string.Empty),
        _ => throw new DomainException($"Unknown status type: {StatusType}"),
    };

    private Order() { }

    public static Order Create(BuyerId buyerId, IReadOnlyList<OrderLine> lines)
    {
        if (lines.Count == 0)
            throw new DomainException("Order must contain at least one line.");

        var now = DateTime.UtcNow;
        var order = new Order
        {
            Id = OrderId.New(),
            BuyerId = buyerId,
            TotalAmount = CalculateTotal(lines),
            StatusType = nameof(OrderStatus.Created),
            StatusAt = now,
        };
        order._lines.AddRange(lines);
        order._domainEvents.Add(
            new OrderEvent.OrderCreated(order.Id, order.BuyerId, order.Lines, order.TotalAmount));
        return order;
    }

    public void MarkPaid(PaymentId paymentId)
    {
        EnsureStatus(nameof(OrderStatus.Created), "paid");

        StatusType = nameof(OrderStatus.Paid);
        StatusAt = DateTime.UtcNow;
        PaymentIdValue = paymentId.Value;
        StatusReason = null;
        _domainEvents.Add(new OrderEvent.OrderPaid(Id, paymentId));
    }

    public void Complete()
    {
        EnsureStatus(nameof(OrderStatus.Paid), "completed");

        StatusType = nameof(OrderStatus.Completed);
        StatusAt = DateTime.UtcNow;
        _domainEvents.Add(new OrderEvent.OrderCompleted(Id));
    }

    public void Cancel(string reason)
    {
        if (StatusType is nameof(OrderStatus.Completed))
            throw new DomainException("Completed orders cannot be cancelled.");

        StatusType = nameof(OrderStatus.Cancelled);
        StatusAt = DateTime.UtcNow;
        StatusReason = reason;
        _domainEvents.Add(new OrderEvent.OrderCancelled(Id, reason));
    }

    public void Refund(string reason)
    {
        if (StatusType is not nameof(OrderStatus.Paid) and not nameof(OrderStatus.Completed))
            throw new DomainException(
                $"Only PAID/COMPLETED orders can be refunded (current: {StatusType}).");

        StatusType = nameof(OrderStatus.Refunded);
        StatusAt = DateTime.UtcNow;
        StatusReason = reason;
    }

    public void ClearDomainEvents() => _domainEvents.Clear();

    private void EnsureStatus(string requiredType, string verb)
    {
        if (StatusType != requiredType)
            throw new DomainException(
                $"Only {requiredType.ToUpper()} orders can be {verb} (current: {StatusType}).");
    }

    private static Money CalculateTotal(IReadOnlyList<OrderLine> lines)
    {
        var currency = lines[0].UnitPrice.Currency;
        var sum = Money.Zero(currency);
        foreach (var line in lines)
            sum += line.Subtotal;
        return sum;
    }
}

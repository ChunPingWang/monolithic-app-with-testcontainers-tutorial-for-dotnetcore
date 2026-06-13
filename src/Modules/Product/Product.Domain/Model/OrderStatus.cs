namespace Product.Domain.Model;

public abstract record OrderStatus
{
    public sealed record Created(DateTime At) : OrderStatus;
    public sealed record Paid(DateTime At, PaymentId PaymentId) : OrderStatus;
    public sealed record Completed(DateTime At) : OrderStatus;
    public sealed record Cancelled(DateTime At, string Reason) : OrderStatus;
    public sealed record Refunded(DateTime At, string Reason) : OrderStatus;
}

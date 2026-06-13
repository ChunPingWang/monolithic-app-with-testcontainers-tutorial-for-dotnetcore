namespace Payment.Domain.Model;

public abstract record PaymentStatus
{
    public sealed record Pending(DateTime At) : PaymentStatus;
    public sealed record Succeeded(DateTime At, string ReceiptObjectKey) : PaymentStatus;
    public sealed record Failed(DateTime At, string Reason) : PaymentStatus;
}

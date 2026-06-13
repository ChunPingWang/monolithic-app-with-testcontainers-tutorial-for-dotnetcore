namespace Payment.Domain.Model;

public readonly record struct PaymentId(Guid Value)
{
    public static PaymentId New() => new(Guid.NewGuid());
}

public readonly record struct OrderRef(Guid Value);

public readonly record struct IdempotencyKey(string Value)
{
    public override string ToString() => Value;
}

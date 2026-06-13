namespace Product.Domain.Model;

public readonly record struct OrderId(Guid Value)
{
    public static OrderId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public readonly record struct BuyerId(Guid Value)
{
    public override string ToString() => Value.ToString();
}

public readonly record struct PaymentId(Guid Value)
{
    public override string ToString() => Value.ToString();
}

using SharedKernel.Domain.Exceptions;

namespace SharedKernel.Domain.ValueObjects;

public readonly record struct Quantity
{
    public int Value { get; }

    public Quantity(int value)
    {
        if (value < 0)
            throw new DomainException($"Quantity cannot be negative: {value}");
        Value = value;
    }

    public static Quantity Zero => new(0);
    public bool IsZero => Value == 0;

    public Quantity Add(Quantity other) => new(Value + other.Value);
    public Quantity Subtract(Quantity other)
    {
        if (Value < other.Value)
            throw new DomainException(
                $"Cannot subtract {other.Value} from {Value} (would go negative)");
        return new Quantity(Value - other.Value);
    }

    public static Quantity operator +(Quantity left, Quantity right) => left.Add(right);
    public static Quantity operator -(Quantity left, Quantity right) => left.Subtract(right);

    public static implicit operator int(Quantity q) => q.Value;
}

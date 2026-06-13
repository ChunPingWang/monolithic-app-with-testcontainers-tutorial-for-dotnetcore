using SharedKernel.Domain.ValueObjects;

namespace Inventory.Domain.Model;

public readonly record struct StockId(Guid Value);
public readonly record struct ProductRef(Guid Value);

public sealed record StockLevel(Quantity Available, Quantity Reserved)
{
    public Quantity Total => Available + Reserved;
    public static StockLevel Empty => new(Quantity.Zero, Quantity.Zero);
}

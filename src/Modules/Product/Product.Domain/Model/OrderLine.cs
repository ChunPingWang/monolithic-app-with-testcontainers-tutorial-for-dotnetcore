using SharedKernel.Domain.ValueObjects;

namespace Product.Domain.Model;

public sealed record OrderLine(ProductId ProductId, int Quantity, Money UnitPrice)
{
    public Money Subtotal => UnitPrice * Quantity;
}

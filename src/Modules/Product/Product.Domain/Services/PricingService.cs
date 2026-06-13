using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.ValueObjects;
using Product.Domain.Model;

namespace Product.Domain.Services;

public sealed class PricingService
{
    public Money CalculateOrderTotal(IReadOnlyList<OrderLine> lines)
    {
        if (lines.Count == 0)
            throw new DomainException("Cannot calculate total for an empty order.");

        var currency = lines[0].UnitPrice.Currency;
        var sum = Money.Zero(currency);
        foreach (var line in lines)
            sum += line.Subtotal;
        return sum;
    }

    public Money ApplyDiscount(Money subtotal, decimal discountPercent)
    {
        if (discountPercent is < 0 or > 100)
            throw new DomainException("Discount must be between 0 and 100.");

        var discounted = subtotal.Amount * (1 - discountPercent / 100m);
        return new Money(decimal.Round(discounted, 2), subtotal.Currency);
    }
}

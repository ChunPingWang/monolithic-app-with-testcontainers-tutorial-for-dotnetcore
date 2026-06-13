using Inventory.Domain.Model;
using SharedKernel.Domain.Exceptions;

namespace Inventory.Domain.Services;

public sealed class StockAllocationService
{
    public void Allocate(Stock stock, int quantity)
    {
        if (stock.Available < quantity)
            throw new DomainException(
                $"Insufficient stock for product {stock.ProductId.Value}: " +
                $"requested {quantity}, available {stock.Available}.");
        stock.Deduct(quantity);
    }
}

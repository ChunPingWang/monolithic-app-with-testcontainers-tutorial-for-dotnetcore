using Inventory.Domain.Model;

namespace Inventory.Domain.Ports.Outbound;

public interface IStockWriteRepository
{
    Task<Stock?> GetByProductAsync(ProductRef productId, CancellationToken ct = default);
    Task AddAsync(Stock stock, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

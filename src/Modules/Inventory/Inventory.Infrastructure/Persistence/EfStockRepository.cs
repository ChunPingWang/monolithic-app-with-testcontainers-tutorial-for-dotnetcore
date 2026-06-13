using Inventory.Domain.Model;
using Inventory.Domain.Ports.Outbound;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Infrastructure.Persistence;

public sealed class EfStockRepository : IStockWriteRepository
{
    private readonly InventoryDbContext _db;

    public EfStockRepository(InventoryDbContext db) { _db = db; }

    public Task<Stock?> GetByProductAsync(ProductRef productId, CancellationToken ct = default) =>
        _db.Stocks.FirstOrDefaultAsync(s => s.ProductId == productId, ct);

    public async Task AddAsync(Stock stock, CancellationToken ct = default)
    {
        await _db.Stocks.AddAsync(stock, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

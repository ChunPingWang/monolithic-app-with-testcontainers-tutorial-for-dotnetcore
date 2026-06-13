using Microsoft.EntityFrameworkCore;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;

namespace Product.Infrastructure.Persistence;

public sealed class EfProductRepository : IProductWriteRepository
{
    private readonly ProductDbContext _db;

    public EfProductRepository(ProductDbContext db)
    {
        _db = db;
    }

    public Task<Domain.Model.Product?> GetAsync(ProductId id, CancellationToken ct = default) =>
        _db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Domain.Model.Product?> GetBySkuAsync(string sku, CancellationToken ct = default) =>
        _db.Products.FirstOrDefaultAsync(p => p.Sku == sku, ct);

    public async Task AddAsync(Domain.Model.Product product, CancellationToken ct = default)
    {
        await _db.Products.AddAsync(product, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

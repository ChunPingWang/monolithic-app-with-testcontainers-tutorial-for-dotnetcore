using Product.Domain.Model;

namespace Product.Domain.Ports.Outbound;

public interface IProductWriteRepository
{
    Task<Product.Domain.Model.Product?> GetAsync(ProductId id, CancellationToken ct = default);
    Task<Product.Domain.Model.Product?> GetBySkuAsync(string sku, CancellationToken ct = default);
    Task AddAsync(Product.Domain.Model.Product product, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

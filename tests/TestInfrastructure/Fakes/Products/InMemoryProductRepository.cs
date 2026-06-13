using System.Collections.Concurrent;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;

namespace TestInfrastructure.Fakes.Products;

public sealed class InMemoryProductRepository : IProductWriteRepository
{
    private readonly ConcurrentDictionary<ProductId, Product.Domain.Model.Product> _products = new();

    public Task<Product.Domain.Model.Product?> GetAsync(ProductId id, CancellationToken ct = default) =>
        Task.FromResult(_products.TryGetValue(id, out var p) ? p : null);

    public Task<Product.Domain.Model.Product?> GetBySkuAsync(string sku, CancellationToken ct = default) =>
        Task.FromResult(_products.Values.FirstOrDefault(p => p.Sku == sku));

    public Task AddAsync(Product.Domain.Model.Product product, CancellationToken ct = default)
    {
        _products[product.Id] = product;
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

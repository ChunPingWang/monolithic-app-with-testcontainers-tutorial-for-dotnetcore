using System.Collections.Concurrent;
using Inventory.Domain.Model;
using Inventory.Domain.Ports.Outbound;

namespace TestInfrastructure.Fakes.Inventory;

public sealed class InMemoryStockRepository : IStockWriteRepository
{
    private readonly ConcurrentDictionary<ProductRef, Stock> _byProduct = new();

    public Task<Stock?> GetByProductAsync(ProductRef productId, CancellationToken ct = default) =>
        Task.FromResult(_byProduct.TryGetValue(productId, out var s) ? s : null);

    public Task AddAsync(Stock stock, CancellationToken ct = default)
    {
        _byProduct[stock.ProductId] = stock;
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    public IReadOnlyDictionary<ProductRef, Stock> Snapshot() => _byProduct;
}

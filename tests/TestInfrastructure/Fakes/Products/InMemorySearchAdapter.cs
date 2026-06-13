using System.Collections.Concurrent;
using Product.Domain.Ports.Outbound;

namespace TestInfrastructure.Fakes.Products;

public sealed class InMemorySearchAdapter : ISearchPort
{
    private readonly ConcurrentDictionary<Guid, ProductSearchHit> _index = new();

    public Task IndexProductAsync(ProductSearchHit hit, CancellationToken ct = default)
    {
        _index[hit.ProductId] = hit;
        return Task.CompletedTask;
    }

    public Task RemoveProductAsync(Guid productId, CancellationToken ct = default)
    {
        _index.TryRemove(productId, out _);
        return Task.CompletedTask;
    }

    public Task<PagedResult<ProductSearchHit>> SearchAsync(ProductSearchQuery query, CancellationToken ct = default)
    {
        IEnumerable<ProductSearchHit> items = _index.Values;
        if (!string.IsNullOrWhiteSpace(query.Keyword))
            items = items.Where(h =>
                h.Name.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase) ||
                h.Description.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase) ||
                h.Sku.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase));
        if (query.MinPrice.HasValue) items = items.Where(h => h.Price >= query.MinPrice.Value);
        if (query.MaxPrice.HasValue) items = items.Where(h => h.Price <= query.MaxPrice.Value);

        var ordered = items.OrderBy(h => h.ProductId).ToList();
        var paged = ordered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        return Task.FromResult(new PagedResult<ProductSearchHit>(paged, ordered.Count, query.Page, query.PageSize));
    }
}

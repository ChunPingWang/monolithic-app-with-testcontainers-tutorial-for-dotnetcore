namespace Product.Domain.Ports.Outbound;

public sealed record ProductSearchHit(
    Guid ProductId,
    string Sku,
    string Name,
    string Description,
    decimal Price,
    string Currency);

public sealed record ProductSearchQuery(
    string? Keyword,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    int Page = 1,
    int PageSize = 20);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    long TotalHits,
    int Page,
    int PageSize);

public interface ISearchPort
{
    Task IndexProductAsync(ProductSearchHit hit, CancellationToken ct = default);
    Task RemoveProductAsync(Guid productId, CancellationToken ct = default);
    Task<PagedResult<ProductSearchHit>> SearchAsync(ProductSearchQuery query, CancellationToken ct = default);
}

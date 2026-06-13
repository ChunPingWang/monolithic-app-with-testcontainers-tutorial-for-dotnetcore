using Nest;
using Product.Domain.Ports.Outbound;

namespace Product.Infrastructure.Search;

public sealed class ElasticSearchAdapter : ISearchPort
{
    private const string IndexName = "products";
    private readonly IElasticClient _client;

    public ElasticSearchAdapter(IElasticClient client)
    {
        _client = client;
    }

    public async Task IndexProductAsync(ProductSearchHit hit, CancellationToken ct = default)
    {
        await _client.IndexAsync(hit, i => i.Index(IndexName).Id(hit.ProductId), ct);
    }

    public async Task RemoveProductAsync(Guid productId, CancellationToken ct = default)
    {
        await _client.DeleteAsync<ProductSearchHit>(productId, d => d.Index(IndexName), ct);
    }

    public async Task<PagedResult<ProductSearchHit>> SearchAsync(ProductSearchQuery query, CancellationToken ct = default)
    {
        var from = (query.Page - 1) * query.PageSize;
        var response = await _client.SearchAsync<ProductSearchHit>(s => s
            .Index(IndexName)
            .From(from)
            .Size(query.PageSize)
            .Query(q =>
            {
                QueryContainer container = +q.MatchAll();
                if (!string.IsNullOrWhiteSpace(query.Keyword))
                    container &= q.MultiMatch(m => m.Query(query.Keyword).Fields(f => f
                        .Field(p => p.Name)
                        .Field(p => p.Description)
                        .Field(p => p.Sku)));
                if (query.MinPrice.HasValue || query.MaxPrice.HasValue)
                    container &= q.Range(r => r
                        .Field(p => p.Price)
                        .GreaterThanOrEquals((double?)query.MinPrice)
                        .LessThanOrEquals((double?)query.MaxPrice));
                return container;
            }), ct);

        return new PagedResult<ProductSearchHit>(
            Items: response.Documents.ToList(),
            TotalHits: response.Total,
            Page: query.Page,
            PageSize: query.PageSize);
    }
}

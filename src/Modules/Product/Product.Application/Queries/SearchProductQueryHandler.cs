using MediatR;
using Product.Domain.Ports.Outbound;

namespace Product.Application.Queries;

public sealed class SearchProductQueryHandler : IRequestHandler<SearchProductQuery, PagedResult<ProductSearchHit>>
{
    private readonly ISearchPort _search;
    private readonly ICachePort _cache;

    public SearchProductQueryHandler(ISearchPort search, ICachePort cache)
    {
        _search = search;
        _cache = cache;
    }

    public async Task<PagedResult<ProductSearchHit>> Handle(SearchProductQuery query, CancellationToken ct)
    {
        var cacheKey = BuildCacheKey(query);
        var cached = await _cache.GetAsync<PagedResult<ProductSearchHit>>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var portQuery = new ProductSearchQuery(query.Keyword, query.MinPrice, query.MaxPrice, query.Page, query.PageSize);
        var result = await _search.SearchAsync(portQuery, ct);

        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(2), ct);
        return result;
    }

    private static string BuildCacheKey(SearchProductQuery q) =>
        $"product:search:{q.Keyword}:{q.MinPrice}:{q.MaxPrice}:{q.Page}:{q.PageSize}";
}

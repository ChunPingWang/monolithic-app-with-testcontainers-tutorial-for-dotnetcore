using FluentAssertions;
using NSubstitute;
using Product.Application.Queries;
using Product.Domain.Ports.Outbound;

namespace Product.Application.Tests;

public class SearchProductQueryHandlerTests
{
    private readonly ISearchPort _search = Substitute.For<ISearchPort>();
    private readonly ICachePort _cache = Substitute.For<ICachePort>();
    private readonly SearchProductQueryHandler _handler;

    public SearchProductQueryHandlerTests()
    {
        _handler = new SearchProductQueryHandler(_search, _cache);
    }

    [Fact]
    public async Task Cache_hit_short_circuits_search()
    {
        var cached = new PagedResult<ProductSearchHit>(
            [new ProductSearchHit(Guid.NewGuid(), "S", "N", "D", 10m, "TWD")],
            1, 1, 20);

        _cache.GetAsync<PagedResult<ProductSearchHit>>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(cached);

        var query = new SearchProductQuery("phone");
        var result = await _handler.Handle(query, CancellationToken.None);

        result.Should().BeSameAs(cached);
        await _search.DidNotReceive().SearchAsync(Arg.Any<ProductSearchQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cache_miss_calls_search_and_writes_back_to_cache()
    {
        _cache.GetAsync<PagedResult<ProductSearchHit>>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((PagedResult<ProductSearchHit>?)null);

        var paged = new PagedResult<ProductSearchHit>([], 0, 1, 20);
        _search.SearchAsync(Arg.Any<ProductSearchQuery>(), Arg.Any<CancellationToken>())
            .Returns(paged);

        var query = new SearchProductQuery("phone");
        var result = await _handler.Handle(query, CancellationToken.None);

        result.Should().BeSameAs(paged);
        await _cache.Received(1).SetAsync(
            Arg.Any<string>(),
            Arg.Is<PagedResult<ProductSearchHit>>(p => ReferenceEquals(p, paged)),
            Arg.Any<TimeSpan?>(),
            Arg.Any<CancellationToken>());
    }
}

using MediatR;
using Product.Domain.Ports.Outbound;

namespace Product.Application.Queries;

public sealed record SearchProductQuery(
    string? Keyword = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<ProductSearchHit>>;

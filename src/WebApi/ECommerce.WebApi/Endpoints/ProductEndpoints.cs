using MediatR;
using Product.Application.Queries;

namespace ECommerce.WebApi.Endpoints;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        group.MapGet("/search", async (
            ISender sender,
            CancellationToken ct,
            string? keyword,
            decimal? minPrice,
            decimal? maxPrice,
            int page = 1,
            int pageSize = 20) =>
        {
            var result = await sender.Send(
                new SearchProductQuery(keyword, minPrice, maxPrice, page, pageSize), ct);
            return Results.Ok(result);
        });

        return app;
    }
}

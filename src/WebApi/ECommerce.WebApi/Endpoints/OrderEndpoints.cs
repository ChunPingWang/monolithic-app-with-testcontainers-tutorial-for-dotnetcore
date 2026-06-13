using Infrastructure.Web.Auth;
using MediatR;
using Product.Application.Commands;

namespace ECommerce.WebApi.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders")
            .RequireAuthorization(AuthPolicies.RequireAuth);

        group.MapPost("/", async (PlaceOrderRequest request, ISender sender, CancellationToken ct) =>
        {
            var lines = request.Lines.Select(l => new PlaceOrderLine(l.ProductId, l.Quantity)).ToList();
            var orderId = await sender.Send(new PlaceOrderCommand(request.BuyerId, lines), ct);
            return Results.Created($"/api/orders/{orderId}", new { orderId });
        });

        return app;
    }
}

public sealed record PlaceOrderRequest(Guid BuyerId, IReadOnlyList<PlaceOrderLineDto> Lines);
public sealed record PlaceOrderLineDto(Guid ProductId, int Quantity);

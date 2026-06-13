using System.Net.Http.Json;
using EndToEnd.Tests.Fixtures;
using FluentAssertions;
using Inventory.Domain.Model;
using Product.Domain.Model;
using SharedKernel.Domain.ValueObjects;

namespace EndToEnd.Tests;

public class SagaCompensationTests : IClassFixture<ECommerceWebFactory>
{
    private readonly ECommerceWebFactory _factory;

    public SagaCompensationTests(ECommerceWebFactory factory) { _factory = factory; }

    [Fact]
    public async Task Order_with_insufficient_stock_succeeds_payment_but_order_stays_pending_completion()
    {
        // Seed product and a stock of only 1 unit
        var product = Product.Domain.Model.Product.Create(
            sku: "SKU-LIMITED", name: "Limited Item", description: "", price: new Money(10m, "TWD"));
        await _factory.Products.AddAsync(product);
        await _factory.Stocks.AddAsync(Stock.Open(new ProductRef(product.Id.Value), 1));

        var http = _factory.CreateClient();
        var request = new
        {
            BuyerId = Guid.NewGuid(),
            Lines = new[] { new { ProductId = product.Id.Value, Quantity = 5 } },
        };

        var response = await http.PostAsJsonAsync("/api/orders", request);
        response.IsSuccessStatusCode.Should().BeTrue();

        // Order for this product family
        var order = _factory.Orders.Snapshot()
            .Single(o => o.Lines.Any(l => l.ProductId.Value == product.Id.Value));

        // Payment for this order succeeded (gateway accepted the charge)
        var payment = _factory.Payments.Snapshot()
            .Single(p => p.OrderId.Value == order.Id.Value);
        payment.Status.Should().BeOfType<Payment.Domain.Model.PaymentStatus.Succeeded>();

        // But inventory deduction failed — order remains in Created state
        order.Status.Should().BeOfType<OrderStatus.Created>(
            "the inventory deduction failed so InventoryDeductedEvent never fired");

        // Stock for THIS product untouched
        var stock = _factory.Stocks.Snapshot()[new ProductRef(product.Id.Value)];
        stock.Available.Should().Be(1);
    }

    [Fact]
    public async Task Cursed_amount_drives_gateway_decline_and_no_inventory_movement()
    {
        // The stub gateway declines amount == 6.66
        var product = Product.Domain.Model.Product.Create(
            sku: "SKU-CURSED", name: "Cursed", description: "", price: new Money(6.66m, "TWD"));
        await _factory.Products.AddAsync(product);
        await _factory.Stocks.AddAsync(Stock.Open(new ProductRef(product.Id.Value), 50));

        var http = _factory.CreateClient();
        var request = new
        {
            BuyerId = Guid.NewGuid(),
            Lines = new[] { new { ProductId = product.Id.Value, Quantity = 1 } },
        };

        var response = await http.PostAsJsonAsync("/api/orders", request);
        response.IsSuccessStatusCode.Should().BeTrue();

        var payment = _factory.Payments.Snapshot().Single(p =>
            p.IdempotencyKey.StartsWith("order:") && p.Amount.Amount == 6.66m);
        payment.Status.Should().BeOfType<Payment.Domain.Model.PaymentStatus.Failed>();

        var stock = _factory.Stocks.Snapshot().Values.Single(s => s.ProductId.Value == product.Id.Value);
        stock.Available.Should().Be(50, "payment failed so stock must remain untouched");
    }
}

using System.Net.Http.Json;
using EndToEnd.Tests.Fixtures;
using FluentAssertions;
using Inventory.Domain.Model;
using Product.Domain.Model;
using SharedKernel.Domain.ValueObjects;

namespace EndToEnd.Tests;

public class HappyPathTests : IClassFixture<ECommerceWebFactory>
{
    private readonly ECommerceWebFactory _factory;

    public HappyPathTests(ECommerceWebFactory factory) { _factory = factory; }

    [Fact]
    public async Task POST_orders_drives_payment_inventory_and_completes_the_order()
    {
        var product = Product.Domain.Model.Product.Create(
            sku: "SKU-IPHONE", name: "iPhone 16", description: "", price: new Money(100m, "TWD"));
        await _factory.Products.AddAsync(product);
        var stock = Stock.Open(new ProductRef(product.Id.Value), 50);
        await _factory.Stocks.AddAsync(stock);

        var http = _factory.CreateClient();
        var request = new
        {
            BuyerId = Guid.NewGuid(),
            Lines = new[] { new { ProductId = product.Id.Value, Quantity = 3 } },
        };

        var response = await http.PostAsJsonAsync("/api/orders", request);

        response.IsSuccessStatusCode.Should().BeTrue(
            $"got {(int)response.StatusCode} {response.ReasonPhrase}: {await response.Content.ReadAsStringAsync()}");

        // Cross-module end-state assertions:
        // Stock dropped from 50 → 47 (deducted by Inventory.PaymentCompletedHandler chain)
        stock.Available.Should().Be(47);
        stock.Reserved.Should().Be(0);

        // Order completed (Product.InventoryDeductedHandler updated state)
        var order = _factory.Orders.Snapshot().Should().ContainSingle().Subject;
        order.Status.Should().BeOfType<OrderStatus.Completed>();

        // Payment succeeded (ProcessPaymentCommandHandler uploaded receipt)
        var payment = _factory.Payments.Snapshot().Should().ContainSingle().Subject;
        payment.Status.Should().BeOfType<Payment.Domain.Model.PaymentStatus.Succeeded>();
    }
}

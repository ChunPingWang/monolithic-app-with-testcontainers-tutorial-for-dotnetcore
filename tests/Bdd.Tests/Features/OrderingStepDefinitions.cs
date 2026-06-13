using System.Net.Http.Json;
using Bdd.Tests.Fixtures;
using FluentAssertions;
using Inventory.Domain.Model;
using Product.Domain.Model;
using Reqnroll;
using SharedKernel.Domain.ValueObjects;
using Xunit;

namespace Bdd.Tests.Features;

[Binding]
public sealed class OrderingStepDefinitions : IClassFixture<ECommerceBddFactory>
{
    private readonly ECommerceBddFactory _factory;
    private readonly Dictionary<string, Product.Domain.Model.Product> _productsByName = new();
    private Guid _lastOrderId;

    public OrderingStepDefinitions(ECommerceBddFactory factory)
    {
        _factory = factory;
    }

    [Given(@"商品 ""(.+)"" 庫存為 (\d+) 單價 (\d+) 元")]
    public async Task Given_a_product_with_stock_and_unit_price(string name, int initialStock, decimal unitPrice)
    {
        var product = Product.Domain.Model.Product.Create(
            sku: $"SKU-{Guid.NewGuid():N}".Substring(0, 32),
            name: name,
            description: string.Empty,
            price: new Money(unitPrice, "TWD"));
        await _factory.Products.AddAsync(product);
        await _factory.Stocks.AddAsync(Stock.Open(new ProductRef(product.Id.Value), initialStock));
        _productsByName[name] = product;
    }

    [When(@"使用者下單購買 (\d+) 件 ""(.+)""")]
    public async Task When_buyer_orders_quantity_of_product(int quantity, string name)
    {
        var product = _productsByName[name];
        var http = _factory.CreateClient();
        var request = new
        {
            BuyerId = Guid.NewGuid(),
            Lines = new[] { new { ProductId = product.Id.Value, Quantity = quantity } },
        };

        var response = await http.PostAsJsonAsync("/api/orders", request);
        response.IsSuccessStatusCode.Should().BeTrue();

        var matched = _factory.Orders.Snapshot()
            .Single(o => o.Lines.Any(l => l.ProductId.Value == product.Id.Value && l.Quantity == quantity));
        _lastOrderId = matched.Id.Value;
    }

    [Then(@"庫存應減少為 (\d+)")]
    public void Then_stock_should_be(int expected)
    {
        var order = _factory.Orders.Snapshot().Single(o => o.Id.Value == _lastOrderId);
        var productId = order.Lines[0].ProductId.Value;
        var stock = _factory.Stocks.Snapshot()[new ProductRef(productId)];
        stock.Available.Should().Be(expected);
    }

    [Then(@"訂單狀態應為 ""(.+)""")]
    public void Then_order_status_should_be(string status)
    {
        var order = _factory.Orders.Snapshot().Single(o => o.Id.Value == _lastOrderId);
        order.Status.GetType().Name.Should().Be(status);
    }

    [Then(@"支付狀態應為 ""(.+)""")]
    public void Then_payment_status_should_be(string status)
    {
        var payment = _factory.Payments.Snapshot()
            .Single(p => p.OrderId.Value == _lastOrderId);
        payment.Status.GetType().Name.Should().Be(status);
    }
}

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Product.Domain.Model;
using Product.Infrastructure.Persistence;
using SharedKernel.Domain.ValueObjects;
using TestInfrastructure.Docker;
using Testcontainers.PostgreSql;

namespace Product.Infrastructure.Tests.Persistence;

public sealed class EfOrderRepositoryTests : IAsyncLifetime
{
    private PostgreSqlContainer? _pg;
    private ProductDbContext? _db;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;

        _pg = new PostgreSqlBuilder().Build();
        await _pg.StartAsync();

        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseNpgsql(_pg.GetConnectionString())
            .Options;
        _db = new ProductDbContext(options);
        await _db.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_db is not null) await _db.DisposeAsync();
        if (_pg is not null) await _pg.DisposeAsync();
    }

    [DockerFact]
    public async Task Add_then_get_round_trips_order_and_lines()
    {
        var repo = new EfOrderRepository(_db!);
        var lines = new[] { new OrderLine(ProductId.New(), 2, new Money(50m, "TWD")) };
        var order = Order.Create(new BuyerId(Guid.NewGuid()), lines);

        await repo.AddAsync(order);
        await repo.SaveChangesAsync();

        // Reload via a fresh context to ensure persistence (not just tracking)
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseNpgsql(_pg!.GetConnectionString())
            .Options;
        await using var fresh = new ProductDbContext(options);
        var loaded = await new EfOrderRepository(fresh).GetAsync(order.Id);

        loaded.Should().NotBeNull();
        loaded!.Lines.Should().HaveCount(1);
        loaded.TotalAmount.Should().Be(new Money(100m, "TWD"));
        loaded.Status.Should().BeOfType<OrderStatus.Created>();
    }

    [DockerFact]
    public async Task MarkPaid_persists_status_change()
    {
        var repo = new EfOrderRepository(_db!);
        var order = Order.Create(
            new BuyerId(Guid.NewGuid()),
            new[] { new OrderLine(ProductId.New(), 1, new Money(10m, "TWD")) });

        await repo.AddAsync(order);
        await repo.SaveChangesAsync();

        var paymentId = new PaymentId(Guid.NewGuid());
        order.MarkPaid(paymentId);
        await repo.SaveChangesAsync();

        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseNpgsql(_pg!.GetConnectionString())
            .Options;
        await using var fresh = new ProductDbContext(options);
        var reloaded = await new EfOrderRepository(fresh).GetAsync(order.Id);

        reloaded!.Status.Should().BeOfType<OrderStatus.Paid>()
            .Which.PaymentId.Should().Be(paymentId);
    }
}

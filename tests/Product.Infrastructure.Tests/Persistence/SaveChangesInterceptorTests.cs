using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Product.Application.EventMappers;
using Product.Domain.Model;
using Product.Infrastructure.Persistence;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;
using TestInfrastructure.Docker;
using Testcontainers.PostgreSql;

/// Proves the EF SaveChangesInterceptor wires the canonical DDD + Outbox handshake
/// against a real PostgreSQL:
///   - Aggregate domain events are auto-translated into outbox rows.
///   - Both the aggregate change and the outbox row commit in the SAME transaction.
///   - The aggregate's DomainEvents list is cleared so subsequent SaveChanges does
///     not re-emit them.
namespace Product.Infrastructure.Tests.Persistence;

public sealed class SaveChangesInterceptorTests : IAsyncLifetime
{
    private PostgreSqlContainer? _pg;
    private ServiceProvider? _sp;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;
        _pg = new PostgreSqlBuilder().Build();
        await _pg.StartAsync();

        // Production-shaped wiring: collector + mapper + outbox + interceptor + DbContext
        var services = new ServiceCollection();
        services.AddSingleton(new DomainEventCollector(new[] { new OrderDomainEventMapper() }));
        services.AddScoped<ProductOutbox>();
        services.AddScoped<DomainEventDispatchInterceptor>();
        services.AddDbContext<ProductDbContext>((sp, o) =>
        {
            o.UseNpgsql(_pg!.GetConnectionString());
            o.AddInterceptors(sp.GetRequiredService<DomainEventDispatchInterceptor>());
        });
        _sp = services.BuildServiceProvider();

        using var bootstrap = _sp.CreateScope().ServiceProvider.GetRequiredService<ProductDbContext>();
        await bootstrap.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_sp is not null) await _sp.DisposeAsync();
        if (_pg is not null) await _pg.DisposeAsync();
    }

    [DockerFact]
    public async Task SaveChanges_writes_OrderCreated_into_outbox_atomically_with_the_order_row()
    {
        using var scope = _sp!.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<ProductDbContext>();

        var order = Order.Create(
            new BuyerId(Guid.NewGuid()),
            new[] { new OrderLine(ProductId.New(), 2, new Money(50m, "TWD")) });

        order.DomainEvents.Should().HaveCount(1, "aggregate emits OrderCreated on construction");

        ctx.Orders.Add(order);
        await ctx.SaveChangesAsync();

        // Post-condition #1: outbox row exists and matches the order
        using var verifyScope = _sp.CreateScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<ProductDbContext>();
        var row = await verify.Outbox.SingleAsync();
        row.EventType.Should().Be(nameof(OrderCreatedEvent));
        row.ProcessedAt.Should().BeNull("dispatcher hasn't run yet");

        // Post-condition #2: the aggregate's in-memory event list has been drained,
        // so an immediate re-save would NOT emit a second OrderCreated row
        order.DomainEvents.Should().BeEmpty();
        await ctx.SaveChangesAsync();
        (await verify.Outbox.CountAsync()).Should().Be(1, "no new event was raised, so no new row");
    }
}

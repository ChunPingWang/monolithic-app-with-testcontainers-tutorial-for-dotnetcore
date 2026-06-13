using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Payment.Domain.Model;
using Payment.Infrastructure.Persistence;
using SharedKernel.Domain.ValueObjects;
using TestInfrastructure.Docker;
using Testcontainers.PostgreSql;

namespace Payment.Infrastructure.Tests.Persistence;

public sealed class EfPaymentRepositoryTests : IAsyncLifetime
{
    private PostgreSqlContainer? _pg;
    private PaymentDbContext? _db;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;
        _pg = new PostgreSqlBuilder().Build();
        await _pg.StartAsync();

        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(_pg.GetConnectionString())
            .Options;
        _db = new PaymentDbContext(options);
        await _db.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_db is not null) await _db.DisposeAsync();
        if (_pg is not null) await _pg.DisposeAsync();
    }

    [DockerFact]
    public async Task Add_then_retrieve_by_idempotency_key()
    {
        var repo = new EfPaymentRepository(_db!);
        var payment = Payment.Domain.Model.Payment.Initiate(
            new OrderRef(Guid.NewGuid()),
            new Money(99m, "TWD"),
            new IdempotencyKey("k-1"));

        await repo.AddAsync(payment);
        await repo.SaveChangesAsync();

        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(_pg!.GetConnectionString())
            .Options;
        await using var fresh = new PaymentDbContext(options);
        var loaded = await new EfPaymentRepository(fresh).GetByIdempotencyKeyAsync("k-1");

        loaded.Should().NotBeNull();
        loaded!.Amount.Should().Be(new Money(99m, "TWD"));
        loaded.Status.Should().BeOfType<PaymentStatus.Pending>();
    }

    [DockerFact]
    public async Task IdempotencyKey_uniqueness_is_enforced()
    {
        var repo = new EfPaymentRepository(_db!);
        await repo.AddAsync(Payment.Domain.Model.Payment.Initiate(
            new OrderRef(Guid.NewGuid()), new Money(10m, "TWD"), new IdempotencyKey("dup")));
        await repo.SaveChangesAsync();

        await repo.AddAsync(Payment.Domain.Model.Payment.Initiate(
            new OrderRef(Guid.NewGuid()), new Money(20m, "TWD"), new IdempotencyKey("dup")));

        var act = async () => await repo.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateException>();
    }
}

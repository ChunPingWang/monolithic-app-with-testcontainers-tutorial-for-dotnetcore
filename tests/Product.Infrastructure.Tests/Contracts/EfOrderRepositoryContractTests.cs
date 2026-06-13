using Microsoft.EntityFrameworkCore;
using Product.Domain.Ports.Outbound;
using Product.Infrastructure.Persistence;
using TestInfrastructure.Contracts;
using TestInfrastructure.Docker;
using Testcontainers.PostgreSql;

namespace Product.Infrastructure.Tests.Contracts;

/// Runs the IOrderWriteRepository consumer contract against the real EF Core +
/// PostgreSQL adapter (via Testcontainers). Inherits the same `[Fact]` methods
/// as the InMemory contract suite — if the real adapter diverges (e.g. drops
/// Money.Currency because of a bad EF mapping), the same assertion fails here.
/// Docker-gated via PortContractBase.EnsureRunnable().
public sealed class EfOrderRepositoryContractTests : OrderWriteRepositoryContract, IAsyncLifetime
{
    private PostgreSqlContainer? _pg;
    protected override bool RequiresDocker => true;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;
        _pg = new PostgreSqlBuilder().Build();
        await _pg.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_pg is not null) await _pg.DisposeAsync();
    }

    protected override async Task<IOrderWriteRepository> CreateRepositoryAsync()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseNpgsql(_pg!.GetConnectionString()).Options;
        var db = new ProductDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return new EfOrderRepository(db);
    }
}

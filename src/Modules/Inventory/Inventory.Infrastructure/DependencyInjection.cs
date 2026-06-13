using Inventory.Domain.Ports.Outbound;
using Inventory.Domain.Services;
using Inventory.Infrastructure.Lock;
using Inventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Inventory.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<InventoryDbContext>(o =>
                o.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable(
                    "__EFMigrationsHistory", InventoryDbContext.SchemaName)));

            services.AddScoped<IStockWriteRepository, EfStockRepository>();
        }

        // Redis distributed lock — fall back to in-process semaphore if Redis isn't configured
        var redisCfg = configuration.GetValue<string>("Redis:Configuration");
        if (!string.IsNullOrWhiteSpace(redisCfg))
        {
            services.AddSingleton<IConnectionMultiplexer>(
                _ => ConnectionMultiplexer.Connect(redisCfg));
            services.AddSingleton<IDistributedLock, RedisLockAdapter>();
        }
        else
        {
            services.AddSingleton<IDistributedLock, SemaphoreLockAdapter>();
        }

        services.AddSingleton<StockAllocationService>();
        return services;
    }
}

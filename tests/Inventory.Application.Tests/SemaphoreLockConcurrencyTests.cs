using FluentAssertions;
using Inventory.Domain.Model;
using Inventory.Domain.Ports.Outbound;
using Inventory.Domain.Services;
using Inventory.Infrastructure.Lock;

namespace Inventory.Application.Tests;

/// Exercises the in-process lock implementation under concurrent allocation requests.
/// This is the same lock interface RedisLockAdapter implements — the contract test ensures
/// invariants hold when contention forces serialization.
public class SemaphoreLockConcurrencyTests
{
    [Fact]
    public async Task Allocator_with_lock_serializes_concurrent_deductions_so_no_oversell()
    {
        var stock = Stock.Open(new ProductRef(Guid.NewGuid()), 100);
        var allocator = new StockAllocationService();
        IDistributedLock lockAdapter = new SemaphoreLockAdapter();

        var tasks = Enumerable.Range(0, 200).Select(async _ =>
        {
            await using var handle = await lockAdapter.AcquireAsync(
                $"stock:{stock.ProductId.Value}", TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
            handle.Should().NotBeNull();
            if (stock.Available >= 1)
                allocator.Allocate(stock, 1);
        });

        await Task.WhenAll(tasks);

        // 200 attempts but only 100 inventory available — final state must be 0, never negative
        stock.Available.Should().Be(0);
    }
}

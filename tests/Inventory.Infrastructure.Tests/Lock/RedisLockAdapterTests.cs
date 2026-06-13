using FluentAssertions;
using Inventory.Infrastructure.Lock;
using StackExchange.Redis;
using TestInfrastructure.Docker;
using Testcontainers.Redis;

namespace Inventory.Infrastructure.Tests.Lock;

public sealed class RedisLockAdapterTests : IAsyncLifetime
{
    private RedisContainer? _redis;
    private IConnectionMultiplexer? _mux;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;
        _redis = new RedisBuilder().Build();
        await _redis.StartAsync();
        _mux = await ConnectionMultiplexer.ConnectAsync(_redis.GetConnectionString());
    }

    public async ValueTask DisposeAsync()
    {
        _mux?.Dispose();
        if (_redis is not null) await _redis.DisposeAsync();
    }

    [DockerFact]
    public async Task Acquire_then_release_lets_a_second_acquirer_proceed()
    {
        var lockAdapter = new RedisLockAdapter(_mux!);
        await using (var handle = await lockAdapter.AcquireAsync(
            "stock:abc", TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100)))
        {
            handle.Should().NotBeNull();

            // Second acquirer times out while the first is held
            var deniedTask = lockAdapter.AcquireAsync("stock:abc", TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100));
            (await deniedTask).Should().BeNull();
        }

        // After dispose, the lock is released; new acquirer succeeds
        var second = await lockAdapter.AcquireAsync("stock:abc", TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100));
        second.Should().NotBeNull();
        await second!.DisposeAsync();
    }

    [DockerFact]
    public async Task TTL_expiration_releases_the_lock_automatically()
    {
        var lockAdapter = new RedisLockAdapter(_mux!);
        var first = await lockAdapter.AcquireAsync("stock:expiring", TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(50));
        first.Should().NotBeNull();
        // Intentionally do NOT dispose — let the TTL expire
        await Task.Delay(500);

        var second = await lockAdapter.AcquireAsync("stock:expiring", TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50));
        second.Should().NotBeNull("after TTL the lock should be reclaimable");
        await second!.DisposeAsync();
    }
}

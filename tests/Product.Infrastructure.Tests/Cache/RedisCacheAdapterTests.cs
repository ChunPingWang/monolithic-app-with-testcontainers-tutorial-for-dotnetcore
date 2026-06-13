using FluentAssertions;
using Product.Infrastructure.Cache;
using StackExchange.Redis;
using TestInfrastructure.Docker;
using Testcontainers.Redis;

namespace Product.Infrastructure.Tests.Cache;

public sealed class RedisCacheAdapterTests : IAsyncLifetime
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

    public sealed record Sample(string Name, int Quantity);

    [DockerFact]
    public async Task Set_then_get_round_trips_object()
    {
        var cache = new RedisCacheAdapter(_mux!);
        var payload = new Sample("Pen", 12);

        await cache.SetAsync("sample:1", payload);
        var loaded = await cache.GetAsync<Sample>("sample:1");

        loaded.Should().BeEquivalentTo(payload);
    }

    [DockerFact]
    public async Task Remove_drops_value()
    {
        var cache = new RedisCacheAdapter(_mux!);
        await cache.SetAsync("sample:2", new Sample("Eraser", 1));
        await cache.RemoveAsync("sample:2");

        var loaded = await cache.GetAsync<Sample>("sample:2");
        loaded.Should().BeNull();
    }

    [DockerFact]
    public async Task Expiry_evicts_key()
    {
        var cache = new RedisCacheAdapter(_mux!);
        await cache.SetAsync("sample:3", new Sample("X", 1), TimeSpan.FromMilliseconds(100));
        await Task.Delay(300);
        var loaded = await cache.GetAsync<Sample>("sample:3");
        loaded.Should().BeNull();
    }
}

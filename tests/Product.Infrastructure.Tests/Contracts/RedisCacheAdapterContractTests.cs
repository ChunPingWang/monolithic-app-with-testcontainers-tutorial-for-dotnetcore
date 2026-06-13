using Product.Domain.Ports.Outbound;
using Product.Infrastructure.Cache;
using StackExchange.Redis;
using TestInfrastructure.Contracts;
using TestInfrastructure.Docker;
using Testcontainers.Redis;

namespace Product.Infrastructure.Tests.Contracts;

/// Runs the ICachePort consumer contract against the real Redis adapter (via
/// Testcontainers). Same `[Fact]` methods as the InMemory cache contract suite —
/// catches divergence between fake and real (e.g. JSON serialization changes,
/// expiry semantics, key encoding).
public sealed class RedisCacheAdapterContractTests : CachePortContract, IAsyncLifetime
{
    private RedisContainer? _redis;
    private IConnectionMultiplexer? _mux;
    protected override bool RequiresDocker => true;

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

    protected override Task<ICachePort> CreateCacheAsync()
        => Task.FromResult<ICachePort>(new RedisCacheAdapter(_mux!));
}

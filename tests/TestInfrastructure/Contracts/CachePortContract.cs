using FluentAssertions;
using Product.Domain.Ports.Outbound;
using Xunit;

namespace TestInfrastructure.Contracts;

/// Consumer-driven contract that EVERY `ICachePort` implementation must satisfy.
/// The cache is on the read-path of SearchProductQueryHandler, so its semantics
/// directly affect query correctness — drift between fake and real is silently
/// catastrophic (e.g. fake returns null but real returns stale data, or vice
/// versa, or one preserves Equality differently after JSON round-trip).
public abstract class CachePortContract : PortContractBase
{
    protected abstract Task<ICachePort> CreateCacheAsync();

    public sealed record CachedItem(string Name, int Score);

    [Fact]
    public async Task Get_for_unknown_key_returns_null()
    {
        EnsureRunnable();
        var cache = await CreateCacheAsync();

        var value = await cache.GetAsync<CachedItem>("absent");

        value.Should().BeNull("missing keys must NOT throw — consumers branch on null");
    }

    [Fact]
    public async Task Set_then_get_round_trips_value()
    {
        EnsureRunnable();
        var cache = await CreateCacheAsync();
        var payload = new CachedItem("hello", 42);

        await cache.SetAsync("k1", payload);
        var loaded = await cache.GetAsync<CachedItem>("k1");

        loaded.Should().BeEquivalentTo(payload,
            "serialization round-trip must preserve every public field — " +
            "JSON's default options drop missing setters / private members");
    }

    [Fact]
    public async Task Set_with_existing_key_replaces_the_value()
    {
        EnsureRunnable();
        var cache = await CreateCacheAsync();

        await cache.SetAsync("k", new CachedItem("first", 1));
        await cache.SetAsync("k", new CachedItem("second", 2));

        var loaded = await cache.GetAsync<CachedItem>("k");
        loaded!.Name.Should().Be("second",
            "Set must be 'last write wins' — never accidentally merge / append");
    }

    [Fact]
    public async Task Remove_drops_the_value()
    {
        EnsureRunnable();
        var cache = await CreateCacheAsync();
        await cache.SetAsync("k", new CachedItem("doomed", 0));

        await cache.RemoveAsync("k");

        var loaded = await cache.GetAsync<CachedItem>("k");
        loaded.Should().BeNull();
    }

    [Fact]
    public async Task Remove_on_unknown_key_does_not_throw()
    {
        EnsureRunnable();
        var cache = await CreateCacheAsync();

        var act = async () => await cache.RemoveAsync("never-set");

        await act.Should().NotThrowAsync(
            "consumers call Remove defensively without first checking existence");
    }
}

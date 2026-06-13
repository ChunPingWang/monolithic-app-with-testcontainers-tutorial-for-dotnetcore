using System.Collections.Concurrent;
using System.Text.Json;
using Product.Domain.Ports.Outbound;

namespace TestInfrastructure.Fakes.Products;

public sealed class InMemoryCacheAdapter : ICachePort
{
    private readonly ConcurrentDictionary<string, string> _store = new();

    public Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        if (!_store.TryGetValue(key, out var raw)) return Task.FromResult<T?>(null);
        return Task.FromResult(JsonSerializer.Deserialize<T>(raw));
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default) where T : class
    {
        _store[key] = JsonSerializer.Serialize(value);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        _store.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}

using System.Text.Json;
using Product.Domain.Ports.Outbound;
using StackExchange.Redis;

namespace Product.Infrastructure.Cache;

public sealed class RedisCacheAdapter : ICachePort
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly IConnectionMultiplexer _redis;

    public RedisCacheAdapter(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        var db = _redis.GetDatabase();
        var value = await db.StringGetAsync(key);
        if (value.IsNullOrEmpty) return null;
        return JsonSerializer.Deserialize<T>((string)value!, JsonOpts);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default) where T : class
    {
        var db = _redis.GetDatabase();
        var payload = JsonSerializer.Serialize(value, JsonOpts);
        await db.StringSetAsync(key, payload, expiry);
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        var db = _redis.GetDatabase();
        await db.KeyDeleteAsync(key);
    }
}

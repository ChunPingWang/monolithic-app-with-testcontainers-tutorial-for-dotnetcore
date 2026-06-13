using Inventory.Domain.Ports.Outbound;
using StackExchange.Redis;

namespace Inventory.Infrastructure.Lock;

public sealed class RedisLockAdapter : IDistributedLock
{
    private readonly IConnectionMultiplexer _redis;

    public RedisLockAdapter(IConnectionMultiplexer redis) { _redis = redis; }

    public async Task<IDistributedLockHandle?> AcquireAsync(
        string resource,
        TimeSpan ttl,
        TimeSpan waitTimeout,
        CancellationToken ct = default)
    {
        var db = _redis.GetDatabase();
        var token = Guid.NewGuid().ToString();
        var deadline = DateTime.UtcNow + waitTimeout;
        var attemptDelay = TimeSpan.FromMilliseconds(25);

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var acquired = await db.StringSetAsync(resource, token, ttl, when: When.NotExists);
            if (acquired) return new Handle(db, resource, token);
            if (DateTime.UtcNow >= deadline) return null;
            await Task.Delay(attemptDelay, ct);
        }
    }

    private sealed class Handle : IDistributedLockHandle
    {
        private const string ReleaseScript = @"
            if redis.call('GET', KEYS[1]) == ARGV[1] then
                return redis.call('DEL', KEYS[1])
            else
                return 0
            end";

        private readonly IDatabase _db;
        private readonly string _token;
        public string Resource { get; }

        public Handle(IDatabase db, string resource, string token)
        {
            _db = db;
            Resource = resource;
            _token = token;
        }

        public async ValueTask DisposeAsync()
        {
            await _db.ScriptEvaluateAsync(ReleaseScript,
                keys: new RedisKey[] { Resource },
                values: new RedisValue[] { _token });
        }
    }
}

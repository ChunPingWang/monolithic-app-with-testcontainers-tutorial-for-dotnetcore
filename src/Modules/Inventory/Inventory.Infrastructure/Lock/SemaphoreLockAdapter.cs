using System.Collections.Concurrent;
using Inventory.Domain.Ports.Outbound;

namespace Inventory.Infrastructure.Lock;

/// In-process fallback used when Redis isn't available. Useful for dev/test only —
/// it does NOT coordinate across processes.
public sealed class SemaphoreLockAdapter : IDistributedLock
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> _semaphores = new();

    public async Task<IDistributedLockHandle?> AcquireAsync(
        string resource,
        TimeSpan ttl,
        TimeSpan waitTimeout,
        CancellationToken ct = default)
    {
        var sem = _semaphores.GetOrAdd(resource, _ => new SemaphoreSlim(1, 1));
        var ok = await sem.WaitAsync(waitTimeout, ct);
        return ok ? new Handle(sem, resource) : null;
    }

    private sealed class Handle : IDistributedLockHandle
    {
        private readonly SemaphoreSlim _sem;
        private int _disposed;
        public string Resource { get; }

        public Handle(SemaphoreSlim sem, string resource) { _sem = sem; Resource = resource; }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                _sem.Release();
            return ValueTask.CompletedTask;
        }
    }
}

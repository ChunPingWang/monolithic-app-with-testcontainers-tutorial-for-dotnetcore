namespace Inventory.Domain.Ports.Outbound;

public interface IDistributedLockHandle : IAsyncDisposable
{
    string Resource { get; }
}

public interface IDistributedLock
{
    Task<IDistributedLockHandle?> AcquireAsync(
        string resource,
        TimeSpan ttl,
        TimeSpan waitTimeout,
        CancellationToken ct = default);
}

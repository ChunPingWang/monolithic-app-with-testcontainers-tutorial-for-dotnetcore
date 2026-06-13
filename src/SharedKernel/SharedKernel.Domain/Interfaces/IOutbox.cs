namespace SharedKernel.Domain.Interfaces;

/// Producer side of the outbox. Handlers call Enqueue BEFORE SaveChanges so that the
/// outbox row commits atomically with the aggregate change that produced it. Each module
/// has its own implementation backed by its own DbContext + outbox table.
public interface IOutbox
{
    void Enqueue(string eventType, string payload);
}

/// Consumer side of the outbox. Drains unprocessed rows from a module's outbox table
/// and publishes them via MediatR. Called inline by command handlers after SaveChanges
/// (for synchronous chain delivery) and periodically by a hosted BackgroundService
/// (safety net for crash-recovery / retry).
public interface IOutboxDispatcher
{
    Task DispatchPendingAsync(CancellationToken ct = default);
}

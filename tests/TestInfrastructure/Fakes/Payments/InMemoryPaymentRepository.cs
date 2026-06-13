using System.Collections.Concurrent;
using Payment.Domain.Model;
using Payment.Domain.Ports.Outbound;

namespace TestInfrastructure.Fakes.Payments;

public sealed class InMemoryPaymentRepository : IPaymentWriteRepository
{
    private readonly ConcurrentDictionary<PaymentId, Payment.Domain.Model.Payment> _byId = new();
    private readonly ConcurrentDictionary<string, PaymentId> _byKey = new();

    public Task<Payment.Domain.Model.Payment?> GetAsync(PaymentId id, CancellationToken ct = default) =>
        Task.FromResult(_byId.TryGetValue(id, out var p) ? p : null);

    public Task<Payment.Domain.Model.Payment?> GetByIdempotencyKeyAsync(string key, CancellationToken ct = default)
    {
        if (_byKey.TryGetValue(key, out var id) && _byId.TryGetValue(id, out var p))
            return Task.FromResult<Payment.Domain.Model.Payment?>(p);
        return Task.FromResult<Payment.Domain.Model.Payment?>(null);
    }

    public Task AddAsync(Payment.Domain.Model.Payment payment, CancellationToken ct = default)
    {
        _byId[payment.Id] = payment;
        _byKey[payment.IdempotencyKey] = payment.Id;
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    public IReadOnlyList<Payment.Domain.Model.Payment> Snapshot() => _byId.Values.ToList();
}

using Microsoft.EntityFrameworkCore;
using Payment.Domain.Model;
using Payment.Domain.Ports.Outbound;

namespace Payment.Infrastructure.Persistence;

public sealed class EfPaymentRepository : IPaymentWriteRepository
{
    private readonly PaymentDbContext _db;

    public EfPaymentRepository(PaymentDbContext db) { _db = db; }

    public Task<Domain.Model.Payment?> GetAsync(PaymentId id, CancellationToken ct = default) =>
        _db.Payments.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Domain.Model.Payment?> GetByIdempotencyKeyAsync(string key, CancellationToken ct = default) =>
        _db.Payments.FirstOrDefaultAsync(p => p.IdempotencyKey == key, ct);

    public async Task AddAsync(Domain.Model.Payment payment, CancellationToken ct = default)
    {
        await _db.Payments.AddAsync(payment, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

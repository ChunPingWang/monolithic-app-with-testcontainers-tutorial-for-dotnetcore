using Payment.Domain.Model;

namespace Payment.Domain.Ports.Outbound;

public interface IPaymentWriteRepository
{
    Task<Payment.Domain.Model.Payment?> GetAsync(PaymentId id, CancellationToken ct = default);
    Task<Payment.Domain.Model.Payment?> GetByIdempotencyKeyAsync(string key, CancellationToken ct = default);
    Task AddAsync(Payment.Domain.Model.Payment payment, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

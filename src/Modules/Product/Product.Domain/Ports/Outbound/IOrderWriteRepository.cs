using Product.Domain.Model;

namespace Product.Domain.Ports.Outbound;

public interface IOrderWriteRepository
{
    Task<Order?> GetAsync(OrderId id, CancellationToken ct = default);
    Task AddAsync(Order order, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

using Microsoft.EntityFrameworkCore;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;

namespace Product.Infrastructure.Persistence;

public sealed class EfOrderRepository : IOrderWriteRepository
{
    private readonly ProductDbContext _db;

    public EfOrderRepository(ProductDbContext db)
    {
        _db = db;
    }

    public Task<Order?> GetAsync(OrderId id, CancellationToken ct = default) =>
        _db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task AddAsync(Order order, CancellationToken ct = default)
    {
        await _db.Orders.AddAsync(order, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

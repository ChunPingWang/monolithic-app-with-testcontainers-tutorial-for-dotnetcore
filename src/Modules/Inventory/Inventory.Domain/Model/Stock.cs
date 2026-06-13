using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.ValueObjects;

namespace Inventory.Domain.Model;

public sealed class Stock : IAggregateRoot
{
    public StockId Id { get; private set; }
    public ProductRef ProductId { get; private set; }
    public int Available { get; private set; }
    public int Reserved { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;
    public void ClearDomainEvents() => _domainEvents.Clear();

    public StockLevel Level => new(new Quantity(Available), new Quantity(Reserved));
    public int TotalOnHand => Available + Reserved;

    private Stock() { }

    public static Stock Open(ProductRef productId, int initialAvailable)
    {
        if (initialAvailable < 0)
            throw new DomainException("Initial stock cannot be negative.");

        return new Stock
        {
            Id = new StockId(Guid.NewGuid()),
            ProductId = productId,
            Available = initialAvailable,
            Reserved = 0,
        };
    }

    public void Deduct(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Deduction quantity must be positive.");
        if (Available < quantity)
            throw new DomainException(
                $"Insufficient stock: requested {quantity}, available {Available}.");

        Available -= quantity;
    }

    public void Replenish(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Replenishment quantity must be positive.");
        Available += quantity;
    }

    public void Reserve(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Reservation quantity must be positive.");
        if (Available < quantity)
            throw new DomainException(
                $"Insufficient stock to reserve: requested {quantity}, available {Available}.");

        Available -= quantity;
        Reserved += quantity;
    }

    public void ReleaseReservation(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Release quantity must be positive.");
        if (Reserved < quantity)
            throw new DomainException(
                $"Cannot release {quantity}: only {Reserved} reserved.");
        Reserved -= quantity;
        Available += quantity;
    }
}

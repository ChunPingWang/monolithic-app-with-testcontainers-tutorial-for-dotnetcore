using FluentAssertions;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;
using SharedKernel.Domain.ValueObjects;
using Xunit;

namespace TestInfrastructure.Contracts;

/// Consumer-driven contract that EVERY `IOrderWriteRepository` implementation must
/// satisfy. Subclasses provide a fresh adapter via `CreateRepositoryAsync()` and
/// the inherited `[Fact]` methods do the rest.
///
/// What the consumer (PlaceOrderCommandHandler) relies on:
///   1. Add + Save makes the order retrievable by id.
///   2. Get for an unknown id returns null (no exception thrown).
///   3. All Order fields round-trip: BuyerId, TotalAmount, every OrderLine.
///   4. Money's Currency code is preserved (not silently dropped).
///   5. Status transitions made BEFORE Save are persisted; the reloaded aggregate
///      shows the post-transition state, not the initial state.
///   6. Repository is not exception-safe to call SaveChanges twice in a row when
///      nothing changed (idempotent no-op).
public abstract class OrderWriteRepositoryContract : PortContractBase
{
    /// Subclasses build a fresh repo per test (Real adapter: spin up a new DbContext;
    /// fake: `new InMemoryOrderRepository()`). Per-test isolation removes flakiness
    /// from shared state.
    protected abstract Task<IOrderWriteRepository> CreateRepositoryAsync();

    private static readonly BuyerId SampleBuyer = new(Guid.NewGuid());
    private static readonly ProductId SampleProduct = ProductId.New();

    private static Order BuildOrder(int quantity = 2, decimal unitPrice = 50m, string currency = "TWD") =>
        Order.Create(SampleBuyer, new[]
        {
            new OrderLine(SampleProduct, quantity, new Money(unitPrice, currency)),
        });

    [Fact]
    public async Task Get_for_unknown_id_returns_null()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();

        var loaded = await repo.GetAsync(OrderId.New());

        loaded.Should().BeNull("a repository must not throw for missing keys");
    }

    [Fact]
    public async Task Add_then_save_then_get_round_trips_OrderId_and_BuyerId()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();
        var order = BuildOrder();

        await repo.AddAsync(order);
        await repo.SaveChangesAsync();

        var loaded = await repo.GetAsync(order.Id);
        loaded.Should().NotBeNull();
        loaded!.Id.Should().Be(order.Id);
        loaded.BuyerId.Should().Be(SampleBuyer);
    }

    [Fact]
    public async Task Round_trip_preserves_all_OrderLines_with_their_Money_amounts()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();
        var order = BuildOrder(quantity: 3, unitPrice: 25.50m, currency: "TWD");

        await repo.AddAsync(order);
        await repo.SaveChangesAsync();

        var loaded = await repo.GetAsync(order.Id);
        loaded!.Lines.Should().ContainSingle();
        var line = loaded.Lines[0];
        line.ProductId.Should().Be(SampleProduct);
        line.Quantity.Should().Be(3);
        line.UnitPrice.Should().Be(new Money(25.50m, "TWD"),
            "Money's Amount AND Currency must both survive the round trip — " +
            "dropping currency is the classic 'tests pass, prod corrupts data' bug");
        loaded.TotalAmount.Should().Be(new Money(76.50m, "TWD"));
    }

    [Fact]
    public async Task Status_persisted_as_Created_when_only_Create_was_called()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();
        var order = BuildOrder();

        await repo.AddAsync(order);
        await repo.SaveChangesAsync();

        var loaded = await repo.GetAsync(order.Id);
        loaded!.Status.Should().BeOfType<OrderStatus.Created>();
    }

    [Fact]
    public async Task Status_transitions_made_before_Save_are_persisted()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();
        var order = BuildOrder();
        var paymentId = new PaymentId(Guid.NewGuid());

        await repo.AddAsync(order);
        order.MarkPaid(paymentId);            // state mutation BEFORE save
        await repo.SaveChangesAsync();

        var loaded = await repo.GetAsync(order.Id);
        var paid = loaded!.Status.Should().BeOfType<OrderStatus.Paid>().Subject;
        paid.PaymentId.Should().Be(paymentId,
            "the persistence layer must capture not just the status discriminator " +
            "but also its associated data (PaymentId, ReceiptKey, Reason, etc.)");
    }

    [Fact]
    public async Task Empty_SaveChanges_is_safe_to_call_repeatedly()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();

        // No mutations queued — every implementation must treat this as a no-op
        var act = async () =>
        {
            await repo.SaveChangesAsync();
            await repo.SaveChangesAsync();
        };

        await act.Should().NotThrowAsync(
            "SaveChanges with nothing to persist is the idempotent path; " +
            "consumers (handlers retrying on transient failure) rely on it being safe.");
    }
}

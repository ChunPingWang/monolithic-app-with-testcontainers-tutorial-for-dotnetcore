using FluentAssertions;
using Product.Domain.Events;
using Product.Domain.Model;
using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.ValueObjects;

namespace Product.Domain.Tests;

public class OrderAggregateTests
{
    private static readonly BuyerId Buyer = new(Guid.NewGuid());
    private static readonly ProductId ProductA = ProductId.New();
    private static readonly Money TwentyTwd = new(20m, "TWD");

    [Fact]
    public void Create_should_set_status_to_Created_and_emit_OrderCreated_event()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 3, TwentyTwd)]);

        order.Status.Should().BeOfType<OrderStatus.Created>();
        order.TotalAmount.Should().Be(new Money(60m, "TWD"));
        order.DomainEvents.Should().ContainSingle(e => e is OrderEvent.OrderCreated);
    }

    [Fact]
    public void Create_with_zero_lines_should_throw()
    {
        var act = () => Order.Create(Buyer, []);
        act.Should().Throw<DomainException>().WithMessage("*at least one line*");
    }

    [Fact]
    public void MarkPaid_from_Created_should_transition_to_Paid()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        var paymentId = new PaymentId(Guid.NewGuid());

        order.MarkPaid(paymentId);

        order.Status.Should().BeOfType<OrderStatus.Paid>()
            .Which.PaymentId.Should().Be(paymentId);
        order.DomainEvents.Should().Contain(e => e is OrderEvent.OrderPaid);
    }

    [Fact]
    public void MarkPaid_twice_should_throw()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        order.MarkPaid(new PaymentId(Guid.NewGuid()));

        var act = () => order.MarkPaid(new PaymentId(Guid.NewGuid()));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Complete_requires_Paid_state()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        var act = () => order.Complete();
        act.Should().Throw<DomainException>().WithMessage("*PAID*");
    }

    [Fact]
    public void Complete_after_Paid_transitions_to_Completed()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        order.MarkPaid(new PaymentId(Guid.NewGuid()));

        order.Complete();

        order.Status.Should().BeOfType<OrderStatus.Completed>();
        order.DomainEvents.Should().Contain(e => e is OrderEvent.OrderCompleted);
    }

    [Fact]
    public void Cancel_from_Completed_should_throw()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        order.MarkPaid(new PaymentId(Guid.NewGuid()));
        order.Complete();

        var act = () => order.Cancel("buyer changed mind");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Refund_from_Created_should_throw()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        var act = () => order.Refund("oops");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void ClearDomainEvents_should_empty_the_list()
    {
        var order = Order.Create(Buyer, [new OrderLine(ProductA, 1, TwentyTwd)]);
        order.DomainEvents.Should().NotBeEmpty();

        order.ClearDomainEvents();

        order.DomainEvents.Should().BeEmpty();
    }
}

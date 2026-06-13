using FluentAssertions;
using Payment.Domain.Model;
using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.ValueObjects;

namespace Payment.Domain.Tests;

public class PaymentAggregateTests
{
    private static readonly OrderRef Order = new(Guid.NewGuid());
    private static readonly Money Amount = new(99m, "TWD");

    [Fact]
    public void Initiate_creates_a_pending_payment()
    {
        var payment = Payment.Domain.Model.Payment.Initiate(Order, Amount, new IdempotencyKey("k1"));

        payment.Status.Should().BeOfType<PaymentStatus.Pending>();
        payment.IdempotencyKey.Should().Be("k1");
        payment.OrderId.Should().Be(Order);
        payment.Amount.Should().Be(Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Initiate_with_non_positive_amount_throws(decimal value)
    {
        var act = () => Payment.Domain.Model.Payment.Initiate(
            Order, new Money(value, "TWD"), new IdempotencyKey("k"));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Initiate_with_empty_idempotency_key_throws()
    {
        var act = () => Payment.Domain.Model.Payment.Initiate(Order, Amount, new IdempotencyKey(" "));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkSucceeded_from_Pending_records_receipt()
    {
        var payment = Payment.Domain.Model.Payment.Initiate(Order, Amount, new IdempotencyKey("k1"));
        payment.MarkSucceeded("receipts/x.pdf");

        var status = payment.Status.Should().BeOfType<PaymentStatus.Succeeded>().Subject;
        status.ReceiptObjectKey.Should().Be("receipts/x.pdf");
    }

    [Fact]
    public void MarkSucceeded_after_failure_throws()
    {
        var payment = Payment.Domain.Model.Payment.Initiate(Order, Amount, new IdempotencyKey("k1"));
        payment.MarkFailed("declined");

        var act = () => payment.MarkSucceeded("r.pdf");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkFailed_from_Pending_records_reason()
    {
        var payment = Payment.Domain.Model.Payment.Initiate(Order, Amount, new IdempotencyKey("k1"));
        payment.MarkFailed("expired card");

        var status = payment.Status.Should().BeOfType<PaymentStatus.Failed>().Subject;
        status.Reason.Should().Be("expired card");
    }
}

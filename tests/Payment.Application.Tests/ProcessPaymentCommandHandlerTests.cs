using System.Text.Json;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Payment.Application.Commands;
using Payment.Domain.Model;
using Payment.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;
using SharedKernel.Domain.ValueObjects;

namespace Payment.Application.Tests;

public class ProcessPaymentCommandHandlerTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly IPaymentWriteRepository _repo = Substitute.For<IPaymentWriteRepository>();
    private readonly IPaymentGateway _gateway = Substitute.For<IPaymentGateway>();
    private readonly ISecretProvider _secrets = Substitute.For<ISecretProvider>();
    private readonly IObjectStorage _storage = Substitute.For<IObjectStorage>();
    private readonly CapturingOutbox _outbox = new();
    private readonly ProcessPaymentCommandHandler _handler;

    public ProcessPaymentCommandHandlerTests()
    {
        _secrets.GetSecretAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("test-api-key");
        _storage.GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("http://fake/receipt");

        _handler = new ProcessPaymentCommandHandler(
            _repo, _gateway, _secrets, _storage,
            _outbox, _outbox,
            NullLogger<ProcessPaymentCommandHandler>.Instance);
    }

    [Fact]
    public async Task Successful_charge_uploads_receipt_and_enqueues_PaymentCompleted_into_outbox()
    {
        _gateway.ChargeAsync(Arg.Any<GatewayChargeRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayChargeResult(true, "prov-123", null));

        var command = new ProcessPaymentCommand(Guid.NewGuid(), 50m, "TWD", "idem-1", []);
        var paymentId = await _handler.Handle(command, CancellationToken.None);

        paymentId.Should().NotBeEmpty();
        await _storage.Received(1).UploadAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Stream>(), "text/plain", Arg.Any<CancellationToken>());

        // Outbox contract:
        //   1. exactly one row was enqueued
        //   2. of the right event type
        //   3. dispatched (inline) — should leave the outbox empty
        _outbox.DispatchedEvents.Should().ContainSingle()
            .Which.EventType.Should().Be(nameof(PaymentCompletedEvent));
        _outbox.Pending.Should().BeEmpty("inline dispatch must drain the queue before the handler returns");
    }

    [Fact]
    public async Task Failed_charge_enqueues_PaymentFailed_with_reason()
    {
        _gateway.ChargeAsync(Arg.Any<GatewayChargeRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayChargeResult(false, string.Empty, "card expired"));

        var command = new ProcessPaymentCommand(Guid.NewGuid(), 50m, "TWD", "idem-2", []);
        await _handler.Handle(command, CancellationToken.None);

        var dispatched = _outbox.DispatchedEvents.Should().ContainSingle().Subject;
        dispatched.EventType.Should().Be(nameof(PaymentFailedEvent));

        var failed = JsonSerializer.Deserialize<PaymentFailedEvent>(dispatched.Payload, JsonOpts);
        failed!.Reason.Should().Be("card expired");
    }

    [Fact]
    public async Task Replay_with_known_idempotency_key_skips_charging_and_outbox()
    {
        var existing = Payment.Domain.Model.Payment.Initiate(
            new OrderRef(Guid.NewGuid()),
            new Money(10m, "TWD"),
            new IdempotencyKey("idem-3"));

        _repo.GetByIdempotencyKeyAsync("idem-3", Arg.Any<CancellationToken>())
            .Returns(existing);

        var command = new ProcessPaymentCommand(Guid.NewGuid(), 10m, "TWD", "idem-3", []);
        var paymentId = await _handler.Handle(command, CancellationToken.None);

        paymentId.Should().Be(existing.Id.Value);
        await _gateway.DidNotReceiveWithAnyArgs().ChargeAsync(default!, default);
        _outbox.DispatchedEvents.Should().BeEmpty();
        _outbox.Pending.Should().BeEmpty();
    }

    /// Test-only outbox that captures enqueued rows and records dispatch order
    /// so assertions can target the contract instead of the publisher.
    private sealed class CapturingOutbox : IOutbox, IOutboxDispatcher
    {
        public List<(string EventType, string Payload)> Pending { get; } = new();
        public List<(string EventType, string Payload)> DispatchedEvents { get; } = new();

        public void Enqueue(string eventType, string payload) => Pending.Add((eventType, payload));

        public Task DispatchPendingAsync(CancellationToken ct = default)
        {
            DispatchedEvents.AddRange(Pending);
            Pending.Clear();
            return Task.CompletedTask;
        }
    }
}

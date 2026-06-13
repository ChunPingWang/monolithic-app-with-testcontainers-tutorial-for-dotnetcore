using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Payment.Application.Commands;
using Payment.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;

namespace Payment.Application.Tests;

/// At-least-once delivery contract: if the inline dispatcher fails AFTER the outbox
/// row has been committed, the row must remain "pending" so a later cycle (the
/// hosted OutboxProcessor) can retry. This test wires the real handler against a
/// flaky dispatcher and asserts the outbox state survives.
public class OutboxAtLeastOnceContractTests
{
    [Fact]
    public async Task Dispatch_failure_after_persist_leaves_event_pending_so_processor_can_retry()
    {
        var repo = Substitute.For<IPaymentWriteRepository>();
        var gateway = Substitute.For<IPaymentGateway>();
        gateway.ChargeAsync(Arg.Any<GatewayChargeRequest>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayChargeResult(true, "prov-1", null));
        var secrets = Substitute.For<ISecretProvider>();
        secrets.GetSecretAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("k");
        var storage = Substitute.For<IObjectStorage>();
        storage.GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("http://r");

        var outbox = new InProcessOutbox();
        var flakyDispatcher = new FlakyDispatcher(outbox, failOnNthCall: 1);

        var handler = new ProcessPaymentCommandHandler(
            repo, gateway, secrets, storage,
            outbox, flakyDispatcher,
            NullLogger<ProcessPaymentCommandHandler>.Instance);

        var act = async () => await handler.Handle(
            new ProcessPaymentCommand(Guid.NewGuid(), 50m, "TWD", "k-1", []),
            CancellationToken.None);

        // The dispatcher throws — the handler propagates the error (the host would
        // surface 500 to the caller)
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*broker*");

        // CRITICAL CONTRACT: the outbox row is STILL pending because the failure
        // happened during dispatch, AFTER the row was committed
        outbox.Pending.Should().ContainSingle(
            "the row commits in the same transaction as the payment update; a downstream " +
            "publish failure must NOT discard it — the hosted processor will redrive it later");

        // Simulate the hosted OutboxProcessor running a subsequent cycle — succeeds now
        await flakyDispatcher.DispatchPendingAsync();
        outbox.Pending.Should().BeEmpty("the second dispatch must clear the backlog");
    }

    private sealed class InProcessOutbox : IOutbox
    {
        public List<(string EventType, string Payload)> Pending { get; } = new();
        public void Enqueue(string eventType, string payload) => Pending.Add((eventType, payload));
    }

    private sealed class FlakyDispatcher : IOutboxDispatcher
    {
        private readonly InProcessOutbox _outbox;
        private readonly int _failOnNthCall;
        private int _callIndex;

        public FlakyDispatcher(InProcessOutbox outbox, int failOnNthCall)
        {
            _outbox = outbox;
            _failOnNthCall = failOnNthCall;
        }

        public Task DispatchPendingAsync(CancellationToken ct = default)
        {
            _callIndex++;
            if (_callIndex == _failOnNthCall)
                throw new InvalidOperationException("transient broker outage");

            _outbox.Pending.Clear();
            return Task.CompletedTask;
        }
    }
}

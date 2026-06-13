using Payment.Domain.Ports.Outbound;

namespace Payment.Infrastructure.Gateway;

/// Demo gateway: succeeds unless the amount equals 6.66 (used in tests to drive failure path).
public sealed class StubPaymentGateway : IPaymentGateway
{
    public Task<GatewayChargeResult> ChargeAsync(GatewayChargeRequest request, CancellationToken ct = default)
    {
        if (request.Amount == 6.66m)
            return Task.FromResult(new GatewayChargeResult(false, string.Empty, "Cursed amount declined"));

        var providerRef = $"prov-{Guid.NewGuid():N}";
        return Task.FromResult(new GatewayChargeResult(true, providerRef, null));
    }
}

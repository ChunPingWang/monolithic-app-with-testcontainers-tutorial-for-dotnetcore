namespace Payment.Domain.Ports.Outbound;

public sealed record GatewayChargeRequest(Guid PaymentId, Guid OrderId, decimal Amount, string Currency, string ApiKey);
public sealed record GatewayChargeResult(bool Success, string ProviderReference, string? FailureReason);

public interface IPaymentGateway
{
    Task<GatewayChargeResult> ChargeAsync(GatewayChargeRequest request, CancellationToken ct = default);
}

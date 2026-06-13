using SharedKernel.Domain.Ports;
using VaultSharp;
using VaultSharp.V1.AuthMethods.Token;

namespace Payment.Infrastructure.Secrets;

public sealed class VaultSecretProvider : ISecretProvider
{
    private readonly IVaultClient _client;
    private readonly string _mountPoint;

    public VaultSecretProvider(string address, string token, string mountPoint = "secret")
    {
        var settings = new VaultClientSettings(address, new TokenAuthMethodInfo(token));
        _client = new VaultClient(settings);
        _mountPoint = mountPoint;
    }

    public async Task<string> GetSecretAsync(string path, CancellationToken ct = default)
    {
        var bag = await GetSecretsAsync(path, ct);
        if (bag.TryGetValue("value", out var v)) return v;
        throw new KeyNotFoundException($"Secret '{path}' has no 'value' field.");
    }

    public async Task<IReadOnlyDictionary<string, string>> GetSecretsAsync(string path, CancellationToken ct = default)
    {
        var secret = await _client.V1.Secrets.KeyValue.V2.ReadSecretAsync(path, mountPoint: _mountPoint);
        var dict = new Dictionary<string, string>();
        foreach (var kv in secret.Data.Data)
            dict[kv.Key] = kv.Value?.ToString() ?? string.Empty;
        return dict;
    }
}

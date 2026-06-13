using SharedKernel.Domain.Ports;

namespace TestInfrastructure.Fakes.SharedKernel;

public sealed class ConfigSecretProvider : ISecretProvider
{
    private readonly Dictionary<string, Dictionary<string, string>> _secrets = new();

    public ConfigSecretProvider Add(string path, Dictionary<string, string> values)
    {
        _secrets[path] = values;
        return this;
    }

    public Task<string> GetSecretAsync(string path, CancellationToken ct = default)
    {
        if (_secrets.TryGetValue(path, out var bag) && bag.TryGetValue("value", out var v))
            return Task.FromResult(v);
        throw new KeyNotFoundException($"Secret {path} not found");
    }

    public Task<IReadOnlyDictionary<string, string>> GetSecretsAsync(string path, CancellationToken ct = default)
    {
        if (_secrets.TryGetValue(path, out var bag))
            return Task.FromResult<IReadOnlyDictionary<string, string>>(bag);
        throw new KeyNotFoundException($"Secret bundle {path} not found");
    }
}

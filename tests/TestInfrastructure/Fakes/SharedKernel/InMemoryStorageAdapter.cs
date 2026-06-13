using System.Collections.Concurrent;
using SharedKernel.Domain.Ports;

namespace TestInfrastructure.Fakes.SharedKernel;

public sealed class InMemoryStorageAdapter : IObjectStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _objects = new();

    public Task EnsureBucketAsync(string bucket, CancellationToken ct = default) => Task.CompletedTask;

    public async Task UploadAsync(string bucket, string objectKey, Stream content, string contentType, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        _objects[Key(bucket, objectKey)] = ms.ToArray();
    }

    public Task<Stream> DownloadAsync(string bucket, string objectKey, CancellationToken ct = default)
    {
        if (!_objects.TryGetValue(Key(bucket, objectKey), out var bytes))
            throw new FileNotFoundException($"{bucket}/{objectKey}");
        return Task.FromResult<Stream>(new MemoryStream(bytes));
    }

    public Task<string> GetPresignedUrlAsync(string bucket, string objectKey, TimeSpan expiry, CancellationToken ct = default) =>
        Task.FromResult($"http://fake-storage/{bucket}/{objectKey}?expires={(int)expiry.TotalSeconds}");

    private static string Key(string bucket, string objectKey) => $"{bucket}:{objectKey}";
}

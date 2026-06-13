namespace SharedKernel.Domain.Ports;

public interface IObjectStorage
{
    Task UploadAsync(
        string bucket,
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken ct = default);

    Task<Stream> DownloadAsync(
        string bucket,
        string objectKey,
        CancellationToken ct = default);

    Task<string> GetPresignedUrlAsync(
        string bucket,
        string objectKey,
        TimeSpan expiry,
        CancellationToken ct = default);

    Task EnsureBucketAsync(string bucket, CancellationToken ct = default);
}

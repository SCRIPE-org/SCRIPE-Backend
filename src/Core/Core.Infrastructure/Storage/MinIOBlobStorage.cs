using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;

namespace Core.Infrastructure.Storage;

/// <summary>
/// MinIO blob storage provider — S3-compatible, self-hosted.
/// Good for on-premises deployments. Uses Minio SDK.
/// </summary>
public sealed class MinIOBlobStorage : IBlobStorage
{
    private readonly IMinioClient _client;
    private readonly BlobStorageSettings _settings;
    private readonly ILogger<MinIOBlobStorage> _logger;

    public MinIOBlobStorage(
        IOptions<BlobStorageSettings> settings,
        ILogger<MinIOBlobStorage> logger
    )
    {
        _settings = settings.Value;

        var builder = new MinioClient()
            .WithEndpoint(_settings.ConnectionString)
            .WithCredentials(_settings.MinIOAccessKey, _settings.MinIOSecretKey);

        if (_settings.MinIOUseSsl)
            builder = builder.WithSSL();

        _client = builder.Build();
        _logger = logger;
    }

    public async Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    )
    {
        var (bucket, key) = ResolveBucketAndKey(container, fileName);
        await EnsureBucketAsync(bucket, ct);

        await _client.PutObjectAsync(
            new PutObjectArgs()
                .WithBucket(bucket)
                .WithObject(key)
                .WithStreamData(data)
                .WithObjectSize(data.Length)
                .WithContentType(contentType ?? "application/octet-stream"),
            ct
        );

        _logger.LogDebug("Uploaded blob to MinIO: {Bucket}/{Key}", bucket, key);

        var protocol = _settings.MinIOUseSsl ? "https" : "http";
        return $"{protocol}://{_settings.ConnectionString}/{bucket}/{key}";
    }

    public async Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var (bucket, key) = ResolveBucketAndKey(container, fileName);
        var ms = new MemoryStream();

        try
        {
            await _client.GetObjectAsync(
                new GetObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(key)
                    .WithCallbackStream(stream => stream.CopyTo(ms)),
                ct
            );

            ms.Position = 0;
            return ms;
        }
        catch
        {
            await ms.DisposeAsync();
            return null;
        }
    }

    public async Task<bool> DeleteAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var (bucket, key) = ResolveBucketAndKey(container, fileName);

        try
        {
            await _client.RemoveObjectAsync(
                new RemoveObjectArgs().WithBucket(bucket).WithObject(key),
                ct
            );

            _logger.LogDebug("Deleted MinIO object: {Bucket}/{Key}", bucket, key);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        var (bucket, key) = ResolveBucketAndKey(container, fileName);
        var expirySeconds = (int)(expiry?.TotalSeconds ?? 3600);

        var url = await _client.PresignedGetObjectAsync(
            new PresignedGetObjectArgs()
                .WithBucket(bucket)
                .WithObject(key)
                .WithExpiry(expirySeconds)
        );

        return url;
    }

    public async Task<bool> ExistsAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var (bucket, key) = ResolveBucketAndKey(container, fileName);

        try
        {
            await _client.StatObjectAsync(
                new StatObjectArgs().WithBucket(bucket).WithObject(key),
                ct
            );
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken ct)
    {
        try
        {
            var exists = await _client.BucketExistsAsync(
                new BucketExistsArgs().WithBucket(bucket),
                ct
            );

            if (!exists)
            {
                await _client.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), ct);
                _logger.LogInformation("Created MinIO bucket: {Bucket}", bucket);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Could not verify or create MinIO bucket {Bucket}. Operation will proceed assuming it exists.",
                bucket
            );
        }
    }

    private (string BucketName, string Key) ResolveBucketAndKey(string container, string fileName)
    {
        var resolvedContainer = ResolveContainer(container);
        if (!string.IsNullOrEmpty(_settings.BucketName))
        {
            return (_settings.BucketName, $"{resolvedContainer}/{fileName}");
        }
        else
        {
            return (resolvedContainer, fileName);
        }
    }

    private string ResolveContainer(string container)
    {
        if (string.IsNullOrEmpty(_settings.ContainerPrefix))
            return container;

        if (container.StartsWith(_settings.ContainerPrefix, StringComparison.OrdinalIgnoreCase))
            return container;

        return $"{_settings.ContainerPrefix}{container}";
    }
}

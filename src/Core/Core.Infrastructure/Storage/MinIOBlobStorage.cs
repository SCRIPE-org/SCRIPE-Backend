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
        var bucket = ResolveContainer(container);
        await EnsureBucketAsync(bucket, ct);

        await _client.PutObjectAsync(
            new PutObjectArgs()
                .WithBucket(bucket)
                .WithObject(fileName)
                .WithStreamData(data)
                .WithObjectSize(data.Length)
                .WithContentType(contentType ?? "application/octet-stream"),
            ct
        );

        _logger.LogDebug("Uploaded blob to MinIO: {Bucket}/{Key}", bucket, fileName);

        var protocol = _settings.MinIOUseSsl ? "https" : "http";
        return $"{protocol}://{_settings.ConnectionString}/{bucket}/{fileName}";
    }

    public async Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var bucket = ResolveContainer(container);
        var ms = new MemoryStream();

        try
        {
            await _client.GetObjectAsync(
                new GetObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(fileName)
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
        var bucket = ResolveContainer(container);

        try
        {
            await _client.RemoveObjectAsync(
                new RemoveObjectArgs().WithBucket(bucket).WithObject(fileName),
                ct
            );

            _logger.LogDebug("Deleted MinIO object: {Bucket}/{Key}", bucket, fileName);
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
        var bucket = ResolveContainer(container);
        var expirySeconds = (int)(expiry?.TotalSeconds ?? 3600);

        var url = await _client.PresignedGetObjectAsync(
            new PresignedGetObjectArgs()
                .WithBucket(bucket)
                .WithObject(fileName)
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
        var bucket = ResolveContainer(container);

        try
        {
            await _client.StatObjectAsync(
                new StatObjectArgs().WithBucket(bucket).WithObject(fileName),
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
        var exists = await _client.BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket), ct);

        if (!exists)
        {
            await _client.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), ct);
            _logger.LogInformation("Created MinIO bucket: {Bucket}", bucket);
        }
    }

    private string ResolveContainer(string container) =>
        string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";
}

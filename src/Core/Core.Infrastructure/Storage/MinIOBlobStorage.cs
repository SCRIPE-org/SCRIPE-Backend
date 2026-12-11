using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace Core.Infrastructure.Storage;

/// <summary>
/// MinIO blob storage provider — S3-compatible, self-hosted.
/// Good for on-premises deployments. Uses Minio SDK.
/// </summary>
public sealed class MinIOBlobStorage : IBlobStorage, IDisposable
{
    private readonly Lazy<IMinioClient> _client;
    private readonly BlobStorageSettings _settings;
    private readonly ILogger<MinIOBlobStorage> _logger;
    private readonly ConcurrentDictionary<string, bool> _ensuredBuckets = new(
        StringComparer.OrdinalIgnoreCase
    );

    public MinIOBlobStorage(
        IOptions<BlobStorageSettings> settings,
        ILogger<MinIOBlobStorage> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
        _client = new Lazy<IMinioClient>(CreateClient);
    }

    private IMinioClient CreateClient()
    {
        if (string.IsNullOrWhiteSpace(_settings.ConnectionString))
            throw new InvalidOperationException(
                "MinIO endpoint ConnectionString is not configured."
            );

        var builder = new MinioClient()
            .WithEndpoint(_settings.ConnectionString)
            .WithCredentials(_settings.MinIOAccessKey, _settings.MinIOSecretKey);

        if (_settings.MinIOUseSsl)
            builder = builder.WithSSL();

        return builder.Build();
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

        MemoryStream? buffered = null;
        try
        {
            var uploadStream = data;
            if (!data.CanSeek)
            {
                buffered = new MemoryStream();
                await data.CopyToAsync(buffered, ct);
                buffered.Position = 0;
                uploadStream = buffered;
            }

            var objectSize = uploadStream.Length - uploadStream.Position;
            await _client.Value.PutObjectAsync(
                new PutObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(key)
                    .WithStreamData(uploadStream)
                    .WithObjectSize(objectSize)
                    .WithContentType(contentType ?? "application/octet-stream"),
                ct
            );
        }
        finally
        {
            if (buffered is not null)
                await buffered.DisposeAsync();
        }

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
            await _client.Value.GetObjectAsync(
                new GetObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(key)
                    .WithCallbackStream(stream => stream.CopyTo(ms)),
                ct
            );

            ms.Position = 0;
            return ms;
        }
        catch (Exception ex) when (ex is ObjectNotFoundException or BucketNotFoundException)
        {
            await ms.DisposeAsync();
            return null;
        }
        catch
        {
            await ms.DisposeAsync();
            throw;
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
            await _client.Value.RemoveObjectAsync(
                new RemoveObjectArgs().WithBucket(bucket).WithObject(key),
                ct
            );

            _logger.LogDebug("Deleted MinIO object: {Bucket}/{Key}", bucket, key);
            return true;
        }
        catch (Exception ex) when (ex is ObjectNotFoundException or BucketNotFoundException)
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

        var url = await _client.Value.PresignedGetObjectAsync(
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
            await _client.Value.StatObjectAsync(
                new StatObjectArgs().WithBucket(bucket).WithObject(key),
                ct
            );
            return true;
        }
        catch (Exception ex) when (ex is ObjectNotFoundException or BucketNotFoundException)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<BlobObjectSummary>> ListAsync(
        string container,
        string? prefix = null,
        CancellationToken ct = default
    )
    {
        var resolvedContainer = ResolveContainer(container);
        var hasSharedBucket = !string.IsNullOrEmpty(_settings.BucketName);
        var bucket = hasSharedBucket ? _settings.BucketName! : resolvedContainer;
        var containerPrefix = hasSharedBucket ? $"{resolvedContainer}/" : string.Empty;
        var cleanPrefix = prefix?.TrimStart('/');
        var minioPrefix = string.IsNullOrEmpty(cleanPrefix)
            ? (hasSharedBucket ? containerPrefix : string.Empty)
            : $"{containerPrefix}{cleanPrefix}";

        var results = new List<BlobObjectSummary>();
        try
        {
            var exists = await _client.Value.BucketExistsAsync(
                new BucketExistsArgs().WithBucket(bucket),
                ct
            );
            if (!exists)
                return [];

            var listArgs = new ListObjectsArgs().WithBucket(bucket).WithRecursive(true);
            if (!string.IsNullOrEmpty(minioPrefix))
                listArgs = listArgs.WithPrefix(minioPrefix);

            await foreach (var item in _client.Value.ListObjectsEnumAsync(listArgs, ct))
            {
                if (item.IsDir)
                    continue;

                var logicalKey =
                    hasSharedBucket
                    && item.Key.StartsWith(containerPrefix, StringComparison.Ordinal)
                        ? item.Key[containerPrefix.Length..]
                        : item.Key;
                DateTimeOffset? lastMod = item.LastModifiedDateTime.HasValue
                    ? new DateTimeOffset(
                        DateTime.SpecifyKind(
                            item.LastModifiedDateTime.Value.ToUniversalTime(),
                            DateTimeKind.Utc
                        )
                    )
                    : null;
                results.Add(new BlobObjectSummary(logicalKey, lastMod));
            }
        }
        catch (BucketNotFoundException)
        {
            return [];
        }

        return results;
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken ct)
    {
        if (_ensuredBuckets.ContainsKey(bucket))
            return;

        var exists = await _client.Value.BucketExistsAsync(
            new BucketExistsArgs().WithBucket(bucket),
            ct
        );

        if (!exists)
        {
            await _client.Value.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), ct);
            _logger.LogInformation("Created MinIO bucket: {Bucket}", bucket);
        }

        _ensuredBuckets.TryAdd(bucket, true);
    }

    public void Dispose()
    {
        if (_client.IsValueCreated)
            _client.Value.Dispose();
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

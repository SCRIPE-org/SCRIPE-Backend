using System.Collections.Concurrent;
using System.Net;
using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Storage;

/// <summary>
/// AWS S3 / Cloudflare R2 blob storage provider.
/// Uses AWSSDK.S3. Buckets are auto-created on first upload when permitted.
/// </summary>
public sealed class AwsS3BlobStorage : IBlobStorage, IDisposable
{
    private readonly Lazy<IAmazonS3> _s3;
    private readonly BlobStorageSettings _settings;
    private readonly ILogger<AwsS3BlobStorage> _logger;
    private readonly ConcurrentDictionary<string, bool> _ensuredBuckets = new(
        StringComparer.OrdinalIgnoreCase
    );

    public AwsS3BlobStorage(
        IOptions<BlobStorageSettings> settings,
        ILogger<AwsS3BlobStorage> logger
    )
    {
        _settings = settings.Value;
        _logger = logger;
        _s3 = new Lazy<IAmazonS3>(CreateClient);
    }

    private IAmazonS3 CreateClient()
    {
        var config = new AmazonS3Config { MaxErrorRetry = 2, Timeout = TimeSpan.FromSeconds(15) };

        if (!string.IsNullOrWhiteSpace(_settings.ConnectionString))
        {
            config.ServiceURL = _settings.ConnectionString;
            config.ForcePathStyle = true;
        }
        else if (!string.IsNullOrWhiteSpace(_settings.AwsRegion))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(_settings.AwsRegion);
        }

        return !string.IsNullOrWhiteSpace(_settings.AwsAccessKey)
            ? new AmazonS3Client(_settings.AwsAccessKey, _settings.AwsSecretKey, config)
            : new AmazonS3Client(config);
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

        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = data,
            ContentType = contentType ?? "application/octet-stream",
            DisablePayloadSigning = true,
        };

        await _s3.Value.PutObjectAsync(request, ct);
        _logger.LogDebug("Uploaded blob to S3: {Bucket}/{Key}", bucket, key);

        return BuildObjectUrl(bucket, key, fileName);
    }

    public async Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        try
        {
            var (bucket, key) = ResolveBucketAndKey(container, fileName);
            var response = await _s3.Value.GetObjectAsync(bucket, key, ct);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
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
            await _s3.Value.DeleteObjectAsync(bucket, key, ct);
            _logger.LogDebug("Deleted S3 object: {Bucket}/{Key}", bucket, key);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        var (bucket, key) = ResolveBucketAndKey(container, fileName);

        if (expiry.HasValue)
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = bucket,
                Key = key,
                Expires = DateTime.UtcNow.Add(expiry.Value),
            };
            return Task.FromResult(_s3.Value.GetPreSignedURL(request));
        }

        return Task.FromResult(BuildObjectUrl(bucket, key, fileName));
    }

    public async Task<bool> ExistsAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        try
        {
            var (bucket, key) = ResolveBucketAndKey(container, fileName);
            await _s3.Value.GetObjectMetadataAsync(bucket, key, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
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
        var s3Prefix = string.IsNullOrEmpty(cleanPrefix)
            ? (hasSharedBucket ? containerPrefix : null)
            : $"{containerPrefix}{cleanPrefix}";

        var results = new List<BlobObjectSummary>();
        try
        {
            string? continuationToken = null;
            do
            {
                var response = await _s3.Value.ListObjectsV2Async(
                    new ListObjectsV2Request
                    {
                        BucketName = bucket,
                        Prefix = s3Prefix,
                        ContinuationToken = continuationToken,
                    },
                    ct
                );

                if (response.S3Objects is { Count: > 0 })
                {
                    foreach (var obj in response.S3Objects)
                    {
                        var logicalKey =
                            hasSharedBucket
                            && obj.Key.StartsWith(containerPrefix, StringComparison.Ordinal)
                                ? obj.Key[containerPrefix.Length..]
                                : obj.Key;
                        DateTimeOffset? lastMod = obj.LastModified.HasValue
                            ? new DateTimeOffset(
                                DateTime.SpecifyKind(
                                    obj.LastModified.Value.ToUniversalTime(),
                                    DateTimeKind.Utc
                                )
                            )
                            : null;
                        results.Add(new BlobObjectSummary(logicalKey, lastMod));
                    }
                }

                continuationToken =
                    response.IsTruncated == true ? response.NextContinuationToken : null;
            } while (!string.IsNullOrEmpty(continuationToken));
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        return results;
    }

    private string BuildObjectUrl(string bucket, string key, string fileName)
    {
        if (
            !string.IsNullOrEmpty(_settings.RequestPath)
            && (
                _settings.RequestPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || _settings.RequestPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return !string.IsNullOrEmpty(_settings.BucketName)
                ? $"{_settings.RequestPath.TrimEnd('/')}/{key}"
                : $"{_settings.RequestPath.TrimEnd('/')}/{bucket}/{fileName}";
        }

        if (!string.IsNullOrEmpty(_settings.ConnectionString))
        {
            var baseEndpoint = _settings.ConnectionString.StartsWith(
                "http",
                StringComparison.OrdinalIgnoreCase
            )
                ? _settings.ConnectionString
                : $"https://{_settings.ConnectionString}";
            return !string.IsNullOrEmpty(_settings.BucketName)
                ? $"{baseEndpoint.TrimEnd('/')}/{bucket}/{key}"
                : $"{baseEndpoint.TrimEnd('/')}/{bucket}/{fileName}";
        }

        return !string.IsNullOrEmpty(_settings.BucketName)
            ? $"https://s3.amazonaws.com/{bucket}/{key}"
            : $"https://{bucket}.s3.amazonaws.com/{fileName}";
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken ct)
    {
        if (_ensuredBuckets.ContainsKey(bucket))
            return;

        try
        {
            await _s3.Value.HeadBucketAsync(new HeadBucketRequest { BucketName = bucket }, ct);
            _ensuredBuckets.TryAdd(bucket, true);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            await _s3.Value.PutBucketAsync(new PutBucketRequest { BucketName = bucket }, ct);
            _logger.LogInformation("Created S3 bucket: {Bucket}", bucket);
            _ensuredBuckets.TryAdd(bucket, true);
        }
        catch (AmazonS3Exception ex)
            when (ex.StatusCode == HttpStatusCode.Forbidden
                || ex.StatusCode == HttpStatusCode.Conflict
            )
        {
            _logger.LogDebug(
                ex,
                "Bucket {Bucket} already owned or bucket creation skipped due to limited IAM permissions.",
                bucket
            );
            _ensuredBuckets.TryAdd(bucket, true);
        }
    }

    public void Dispose()
    {
        if (_s3.IsValueCreated)
            _s3.Value.Dispose();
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

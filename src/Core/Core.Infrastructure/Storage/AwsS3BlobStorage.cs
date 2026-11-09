using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Storage;

/// <summary>
/// AWS S3 blob storage provider.
/// Uses AWSSDK.S3. Buckets are auto-created on first upload.
/// </summary>
public sealed class AwsS3BlobStorage : IBlobStorage
{
    private readonly IAmazonS3 _s3;
    private readonly BlobStorageSettings _settings;
    private readonly ILogger<AwsS3BlobStorage> _logger;

    public AwsS3BlobStorage(
        IOptions<BlobStorageSettings> settings,
        ILogger<AwsS3BlobStorage> logger
    )
    {
        _settings = settings.Value;

        var config = new AmazonS3Config();

        if (!string.IsNullOrEmpty(_settings.ConnectionString))
        {
            config.ServiceURL = _settings.ConnectionString;
            config.ForcePathStyle = true;
        }
        else if (!string.IsNullOrEmpty(_settings.AwsRegion))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(_settings.AwsRegion);
        }

        if (!string.IsNullOrEmpty(_settings.AwsAccessKey))
            _s3 = new AmazonS3Client(_settings.AwsAccessKey, _settings.AwsSecretKey, config);
        else
            _s3 = new AmazonS3Client(config);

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

        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = data,
            ContentType = contentType ?? "application/octet-stream",
            DisablePayloadSigning = true,
        };

        await _s3.PutObjectAsync(request, ct);
        _logger.LogDebug("Uploaded blob to S3: {Bucket}/{Key}", bucket, key);

        if (
            !string.IsNullOrEmpty(_settings.RequestPath)
            && (
                _settings.RequestPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || _settings.RequestPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            if (!string.IsNullOrEmpty(_settings.BucketName))
            {
                return $"{_settings.RequestPath.TrimEnd('/')}/{key}";
            }
            return $"{_settings.RequestPath.TrimEnd('/')}/{bucket}/{fileName}";
        }

        if (!string.IsNullOrEmpty(_settings.ConnectionString))
        {
            var baseEndpoint = _settings.ConnectionString.StartsWith(
                "http",
                StringComparison.OrdinalIgnoreCase
            )
                ? _settings.ConnectionString
                : $"https://{_settings.ConnectionString}";
            if (!string.IsNullOrEmpty(_settings.BucketName))
            {
                return $"{baseEndpoint.TrimEnd('/')}/{bucket}/{key}";
            }
            return $"{baseEndpoint.TrimEnd('/')}/{bucket}/{fileName}";
        }

        if (!string.IsNullOrEmpty(_settings.BucketName))
        {
            return $"https://s3.amazonaws.com/{bucket}/{key}";
        }
        return $"https://{bucket}.s3.amazonaws.com/{fileName}";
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
            var response = await _s3.GetObjectAsync(bucket, key, ct);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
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
            await _s3.DeleteObjectAsync(bucket, key, ct);
            _logger.LogDebug("Deleted S3 object: {Bucket}/{Key}", bucket, key);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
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
            return Task.FromResult(_s3.GetPreSignedURL(request));
        }

        if (
            !string.IsNullOrEmpty(_settings.RequestPath)
            && (
                _settings.RequestPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || _settings.RequestPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            if (!string.IsNullOrEmpty(_settings.BucketName))
            {
                return Task.FromResult($"{_settings.RequestPath.TrimEnd('/')}/{key}");
            }
            return Task.FromResult($"{_settings.RequestPath.TrimEnd('/')}/{bucket}/{fileName}");
        }

        if (!string.IsNullOrEmpty(_settings.ConnectionString))
        {
            var baseEndpoint = _settings.ConnectionString.StartsWith(
                "http",
                StringComparison.OrdinalIgnoreCase
            )
                ? _settings.ConnectionString
                : $"https://{_settings.ConnectionString}";
            if (!string.IsNullOrEmpty(_settings.BucketName))
            {
                return Task.FromResult($"{baseEndpoint.TrimEnd('/')}/{bucket}/{key}");
            }
            return Task.FromResult($"{baseEndpoint.TrimEnd('/')}/{bucket}/{fileName}");
        }

        if (!string.IsNullOrEmpty(_settings.BucketName))
        {
            return Task.FromResult($"https://s3.amazonaws.com/{bucket}/{key}");
        }
        return Task.FromResult($"https://{bucket}.s3.amazonaws.com/{fileName}");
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
            await _s3.GetObjectMetadataAsync(bucket, key, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken ct)
    {
        try
        {
            if (!await AmazonS3Util.DoesS3BucketExistV2Async(_s3, bucket))
            {
                await _s3.PutBucketAsync(bucket, ct);
                _logger.LogInformation("Created S3 bucket: {Bucket}", bucket);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Could not verify or create bucket {Bucket}. Operation will proceed assuming it exists.",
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

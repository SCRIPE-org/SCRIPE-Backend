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
        if (!string.IsNullOrEmpty(_settings.AwsRegion))
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(_settings.AwsRegion);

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
        var bucket = ResolveContainer(container);
        await EnsureBucketAsync(bucket, ct);

        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = fileName,
            InputStream = data,
            ContentType = contentType ?? "application/octet-stream",
        };

        await _s3.PutObjectAsync(request, ct);
        _logger.LogDebug("Uploaded blob to S3: {Bucket}/{Key}", bucket, fileName);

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
            var response = await _s3.GetObjectAsync(ResolveContainer(container), fileName, ct);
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
        var bucket = ResolveContainer(container);
        try
        {
            await _s3.DeleteObjectAsync(bucket, fileName, ct);
            _logger.LogDebug("Deleted S3 object: {Bucket}/{Key}", bucket, fileName);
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
        var bucket = ResolveContainer(container);

        if (expiry.HasValue)
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = bucket,
                Key = fileName,
                Expires = DateTime.UtcNow.Add(expiry.Value),
            };
            return Task.FromResult(_s3.GetPreSignedURL(request));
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
            await _s3.GetObjectMetadataAsync(ResolveContainer(container), fileName, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken ct)
    {
        if (!await AmazonS3Util.DoesS3BucketExistV2Async(_s3, bucket))
        {
            await _s3.PutBucketAsync(bucket, ct);
            _logger.LogInformation("Created S3 bucket: {Bucket}", bucket);
        }
    }

    private string ResolveContainer(string container) =>
        string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";
}

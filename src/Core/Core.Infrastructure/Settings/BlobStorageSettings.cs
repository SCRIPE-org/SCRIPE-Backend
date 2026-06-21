namespace Core.Infrastructure.Settings;

/// <summary>
/// Blob storage configuration.
/// Switch providers via appsettings: Local, AzureBlob, AwsS3, MinIO.
/// </summary>
public sealed class BlobStorageSettings
{
    public const string SectionName = "BlobStorage";

    /// <summary>
    /// Storage provider: Local, AzureBlob, AwsS3, MinIO.
    /// </summary>
    public string Provider { get; set; } = "Local";

    /// <summary>
    /// Base path for local file storage (relative to content root).
    /// Only used when Provider = "Local".
    /// </summary>
    public string BasePath { get; set; } = "FileHost";

    /// <summary>
    /// Request path prefix for serving local files (e.g., "/api/files/blobs").
    /// Only used when Provider = "Local".
    /// </summary>
    public string RequestPath { get; set; } = "/api/files/blobs";

    /// <summary>
    /// Connection string for cloud providers.
    /// Azure: "DefaultEndpointsProtocol=https;AccountName=...;AccountKey=...;EndpointSuffix=..."
    /// AWS: Not used (uses AWS SDK credential chain).
    /// MinIO: "endpoint:port".
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Optional prefix prepended to all container names.
    /// Useful for isolating environments: "dev-", "staging-", "prod-".
    /// </summary>
    public string? ContainerPrefix { get; set; }

    /// <summary>
    /// AWS region (e.g., "us-east-1"). Only for AwsS3 provider.
    /// </summary>
    public string? AwsRegion { get; set; }

    /// <summary>
    /// AWS access key. Only for AwsS3 provider.
    /// Prefer IAM roles in production.
    /// </summary>
    public string? AwsAccessKey { get; set; }

    /// <summary>
    /// AWS secret key. Only for AwsS3 provider.
    /// </summary>
    public string? AwsSecretKey { get; set; }

    /// <summary>
    /// MinIO access key.
    /// </summary>
    public string? MinIOAccessKey { get; set; }

    /// <summary>
    /// MinIO secret key.
    /// </summary>
    public string? MinIOSecretKey { get; set; }

    /// <summary>
    /// Whether MinIO uses HTTPS.
    /// </summary>
    public bool MinIOUseSsl { get; set; } = false;

    /// <summary>
    /// Optional single bucket name.
    /// When set, all containers are routed to this bucket as folders (key path prefixes).
    /// </summary>
    public string? BucketName { get; set; }
}

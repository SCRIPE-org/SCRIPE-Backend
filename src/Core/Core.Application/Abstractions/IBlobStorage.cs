namespace Core.Application.Abstractions;

/// <summary>
/// Cloud storage abstraction for file uploads.
/// Swap providers by config: Local, AzureBlob, AwsS3, MinIO.
/// </summary>
public interface IBlobStorage
{
    /// <summary>
    /// Upload a file to blob storage.
    /// </summary>
    /// <param name="container">Logical container/bucket name (e.g., "tenant-logos").</param>
    /// <param name="fileName">File name with extension (e.g., "logo.png").</param>
    /// <param name="data">File content stream.</param>
    /// <param name="contentType">MIME type (e.g., "image/png"). Optional — auto-detected if null.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Public or relative URL to access the file.</returns>
    Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Download a file from blob storage.
    /// </summary>
    /// <returns>File content stream, or null if not found.</returns>
    Task<Stream?> DownloadAsync(string container, string fileName, CancellationToken ct = default);

    /// <summary>
    /// Delete a file from blob storage.
    /// </summary>
    /// <returns>True if deleted, false if not found.</returns>
    Task<bool> DeleteAsync(string container, string fileName, CancellationToken ct = default);

    /// <summary>
    /// Get a URL to access the file. For cloud providers, this may be a signed/SAS URL.
    /// </summary>
    /// <param name="container">Container/bucket name.</param>
    /// <param name="fileName">File name.</param>
    /// <param name="expiry">Optional expiry for signed URLs. Null = permanent/public URL.</param>
    /// <returns>URL string.</returns>
    Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a file exists in blob storage.
    /// </summary>
    Task<bool> ExistsAsync(string container, string fileName, CancellationToken ct = default);
}

namespace Core.Application.Abstractions;

/// <summary>
/// Download service for serving files with resumable downloads.
/// </summary>
public interface IDownloadService
{
    /// <summary>
    /// Get file info for download.
    /// </summary>
    Task<DownloadInfo?> GetDownloadInfoAsync(string filePath, CancellationToken ct = default);

    /// <summary>
    /// Get a stream for the requested file range.
    /// </summary>
    Task<Stream?> GetFileStreamAsync(
        string filePath,
        long? rangeStart = null,
        long? rangeEnd = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Create a temporary download session for secure downloads.
    /// </summary>
    Task<string> CreateDownloadSessionAsync(
        string filePath,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validate and get file path from download session.
    /// </summary>
    Task<string?> ValidateSessionAsync(string sessionId, CancellationToken ct = default);
}

/// <summary>
/// Download file information.
/// </summary>
public sealed record DownloadInfo(
    string FileName,
    string ContentType,
    long FileSize,
    DateTime LastModified,
    string ETag
);

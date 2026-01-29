namespace Core.Application.DTOs;

/// <summary>
/// Information about a downloadable file.
/// </summary>
public sealed record DownloadInfoDto(
    string DownloadId,
    string FileName,
    string ContentType,
    long FileSize,
    DateTime ExpiresAt
);

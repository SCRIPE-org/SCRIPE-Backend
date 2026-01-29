namespace Core.Application.DTOs;

/// <summary>
/// Status of an upload operation.
/// </summary>
public sealed record UploadStatusDto(
    string UploadId,
    string FileName,
    long TotalBytes,
    long UploadedBytes,
    int PercentComplete,
    string Status,
    string? Url
);

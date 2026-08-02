namespace Media.Application.DTOs;

/// <summary>
/// Response DTO containing metadata of a media file.
/// </summary>
public sealed record MediaFileResponse(
    Guid Id,
    string Name,
    string FileName,
    string ContentType,
    long Size,
    string PublicUrl,
    Guid? FolderId,
    DateTime CreatedAt
);

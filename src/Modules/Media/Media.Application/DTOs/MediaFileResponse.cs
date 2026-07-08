namespace Media.Application.DTOs;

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

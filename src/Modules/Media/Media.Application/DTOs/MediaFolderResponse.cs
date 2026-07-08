namespace Media.Application.DTOs;

public sealed record MediaFolderResponse(
    Guid Id,
    string Name,
    Guid? ParentFolderId,
    DateTime CreatedAt
);

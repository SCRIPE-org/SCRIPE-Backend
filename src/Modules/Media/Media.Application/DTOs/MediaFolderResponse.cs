namespace Media.Application.DTOs;

/// <summary>
/// Response DTO containing metadata of a media folder.
/// </summary>
public sealed record MediaFolderResponse(
    Guid Id,
    string Name,
    Guid? ParentFolderId,
    DateTime CreatedAt
);

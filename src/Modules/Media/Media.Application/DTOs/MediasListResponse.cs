namespace Media.Application.DTOs;

/// <summary>
/// Response DTO for medias list (GET list)
/// </summary>
public sealed record MediasListResponse(
    string Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt
);

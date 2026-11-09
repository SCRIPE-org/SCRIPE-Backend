namespace Media.Application.DTOs;

/// <summary>
/// Response DTO for medias details (GET by ID)
/// </summary>
public sealed record MediasResponse(
    string Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

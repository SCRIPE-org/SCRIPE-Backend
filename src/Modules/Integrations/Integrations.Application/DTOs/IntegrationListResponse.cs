namespace Integrations.Application.DTOs;

/// <summary>
/// Response DTO for integration list (GET list)
/// </summary>
public sealed record IntegrationListResponse(
    string Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt
);

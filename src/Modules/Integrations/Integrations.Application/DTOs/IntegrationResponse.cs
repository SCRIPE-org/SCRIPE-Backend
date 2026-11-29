namespace Integrations.Application.DTOs;

/// <summary>
/// Response DTO for integration details (GET by ID)
/// </summary>
public sealed record IntegrationResponse(
    string Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

namespace Compliance.Application.DTOs;

/// <summary>
      /// Response DTO for compliances details (GET by ID)
      /// </summary>
public sealed record CompliancesResponse(
string Id,
string Name,
string? Description,
bool IsActive,
DateTime CreatedAt,
DateTime? ModifiedAt
);
namespace Compliance.Application.DTOs;

/// <summary>
      /// Response DTO for compliances list (GET list)
      /// </summary>
public sealed record CompliancesListResponse(
string Id,
string Name,
string? Description,
bool IsActive,
DateTime CreatedAt
);
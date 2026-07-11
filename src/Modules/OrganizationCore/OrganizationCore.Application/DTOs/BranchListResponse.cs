namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// Branch list response DTO (used in paginated lists)
      /// </summary>
public sealed record BranchListResponse(
string Id,
string Name,
string? TimeZone
);
namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// Site detail response DTO
      /// </summary>
public sealed record SiteResponse(
string Id,
string Name,
Guid BranchId,
string? Address,
string? TimeZone,
DateTime CreatedAt,
DateTime? ModifiedAt
);
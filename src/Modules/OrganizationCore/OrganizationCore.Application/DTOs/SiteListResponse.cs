namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// Site list response DTO (used in paginated lists)
      /// </summary>
public sealed record SiteListResponse(
string Id,
string Name,
string? Address,
string? TimeZone
);
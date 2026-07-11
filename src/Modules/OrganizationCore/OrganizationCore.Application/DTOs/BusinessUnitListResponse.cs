namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// BusinessUnit list response DTO (used in paginated lists)
      /// </summary>
public sealed record BusinessUnitListResponse(
string Id,
string Name
);
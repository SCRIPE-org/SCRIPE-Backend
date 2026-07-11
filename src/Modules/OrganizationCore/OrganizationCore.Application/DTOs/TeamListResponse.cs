namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// Team list response DTO (used in paginated lists)
      /// </summary>
public sealed record TeamListResponse(
string Id,
string Name
);
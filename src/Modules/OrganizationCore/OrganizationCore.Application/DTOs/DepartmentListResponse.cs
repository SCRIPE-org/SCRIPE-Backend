namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// Department list response DTO (used in paginated lists)
      /// </summary>
public sealed record DepartmentListResponse(
string Id,
string Name
);
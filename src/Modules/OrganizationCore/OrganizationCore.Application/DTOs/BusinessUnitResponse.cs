namespace OrganizationCore.Application.DTOs;

/// <summary>
      /// BusinessUnit detail response DTO
      /// </summary>
public sealed record BusinessUnitResponse(
string Id,
string Name,
Guid LegalEntityId,
Guid? ParentBusinessUnitId,
DateTime CreatedAt,
DateTime? ModifiedAt
);
namespace OrganizationCore.Application.DTOs;

/// <summary>
/// BusinessUnit detail response DTO
/// </summary>
public sealed record BusinessUnitResponse(
    string Id,
    string Name,
    string LegalEntityId,
    string? ParentBusinessUnitId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

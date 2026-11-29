namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Team detail response DTO
/// </summary>
public sealed record TeamResponse(
    string Id,
    string Name,
    string DepartmentId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

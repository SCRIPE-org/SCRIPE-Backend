namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Department detail response DTO
/// </summary>
public sealed record DepartmentResponse(
    string Id,
    string Name,
    string BranchId,
    string? ParentDepartmentId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

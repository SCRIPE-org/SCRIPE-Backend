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
    DateTime? ModifiedAt,
    string Code = "",
    string NameEn = "",
    string NameAr = "",
    string? BranchName = null,
    string? ParentDepartmentName = null,
    bool IsActive = true,
    string? Description = null
);

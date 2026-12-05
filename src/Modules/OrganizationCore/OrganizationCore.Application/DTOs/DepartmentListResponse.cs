namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Department list response DTO (used in paginated lists)
/// </summary>
public sealed record DepartmentListResponse(
    string Id,
    string Name,
    string Code = "",
    string NameEn = "",
    string NameAr = "",
    string BranchId = "",
    string? BranchName = null,
    string? ParentDepartmentId = null,
    string? ParentDepartmentName = null,
    bool IsActive = true,
    string? Description = null,
    DateTime? CreatedAt = null,
    DateTime? ModifiedAt = null
);

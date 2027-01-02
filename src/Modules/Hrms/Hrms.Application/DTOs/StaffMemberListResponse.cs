namespace Hrms.Application.DTOs;

/// <summary>
/// StaffMember list response DTO (Employee Directory row)
/// </summary>
public sealed record StaffMemberListResponse(
    string Id,
    string? IdentityUserId,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string? JobTitle,
    DateTime HireDate,
    string? HomeBranchId,
    string? PrimaryDepartmentId,
    string? JobDefinitionId,
    string? JobGradeId,
    string? DirectManagerId,
    string Status,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    DateTime? EndDate = null,
    string? HomeBranchName = null,
    string? FullName = null,
    string? PrimaryDepartmentName = null,
    string? JobGradeLabel = null,
    string? DirectManagerName = null,
    string? PrimaryDepartmentCode = null,
    string? PrimaryDepartmentNameEn = null,
    string? PrimaryDepartmentNameAr = null,
    DateTime? ProbationStartDate = null,
    DateTime? ProbationEndDate = null,
    string? ProbationOutcome = null
);

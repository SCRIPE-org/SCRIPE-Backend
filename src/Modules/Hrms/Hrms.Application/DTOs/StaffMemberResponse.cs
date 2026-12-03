namespace Hrms.Application.DTOs;

/// <summary>
/// StaffMember detail response DTO (Employee Profile)
/// </summary>
public sealed record StaffMemberResponse(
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
    IReadOnlyList<string> AdditionalDepartmentIds,
    string? JobDefinitionId,
    string? JobGradeId,
    string? DirectManagerId,
    string Status,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    DateTime? EndDate = null,
    string? TerminationReason = null,
    string? TerminationNotes = null,
    DateTime? ProbationStartDate = null,
    DateTime? ProbationEndDate = null,
    string? ProbationOutcome = null,
    string? ProbationNotes = null,
    string? HomeBranchName = null,
    string? FullName = null,
    string? PrimaryDepartmentName = null,
    IReadOnlyList<string>? AdditionalDepartmentNames = null,
    string? JobGradeLabel = null,
    string? DirectManagerName = null,
    string? PrimaryDepartmentCode = null,
    string? PrimaryDepartmentNameEn = null,
    string? PrimaryDepartmentNameAr = null,
    byte[]? RowVersion = null
);

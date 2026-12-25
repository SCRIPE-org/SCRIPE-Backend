using Core.Application.Common;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

/// <summary>
/// Input payload for creating a validated <see cref="StaffMember"/> and its initial hire lifecycle record.
/// Supports both encrypted string IDs (API commands) and pre-resolved raw GUIDs (internal workflows such as candidate conversion).
/// </summary>
public sealed record StaffMemberCreationInput(
    Guid TenantId,
    string? IdentityUserId = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? JobTitle = null,
    string? EmployeeCode = null,
    DateTime? HireDate = null,
    string? HomeBranchId = null,
    Guid? HomeBranchGuid = null,
    string? PrimaryDepartmentId = null,
    Guid? PrimaryDepartmentGuid = null,
    List<string>? AdditionalDepartmentIds = null,
    string? JobDefinitionId = null,
    Guid? JobDefinitionGuid = null,
    string? JobGradeId = null,
    Guid? JobGradeGuid = null,
    string? DirectManagerId = null,
    bool IsActive = true,
    DateTime? ProbationStartDate = null,
    DateTime? ProbationEndDate = null,
    string? FullName = null,
    string? HireReason = null,
    WorkerCategory? WorkerCategory = null,
    string? TradeSpecialty = null,
    string? SubcontractorName = null,
    string? SubcontractReference = null,
    bool? IsSubjectToSocialInsurance = null
);

public sealed record StaffMemberCreationResult(
    StaffMember StaffMember,
    EmploymentLifecycleChange? LifecycleChange
);

/// <summary>
/// Shared application service encapsulating validated employee creation (code generation,
/// branch/department/job/grade/manager validation, quota check, and initial Hire lifecycle change).
/// Does not commit the Unit of Work so callers control transaction boundaries.
/// </summary>
public interface IStaffMemberCreationService
{
    Task<Result<StaffMemberCreationResult>> CreateAsync(
        StaffMemberCreationInput input,
        CancellationToken ct = default
    );
}

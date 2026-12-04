using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffMemberByIdQuery
/// </summary>
public sealed class GetStaffMemberByIdQueryHandler
    : IRequestHandler<GetStaffMemberByIdQuery, Result<StaffMemberResponse>>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IJobDefinitionRepository? _jobDefinitionRepository;
    private readonly IJobGradeRepository? _jobGradeRepository;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetStaffMemberByIdQueryHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<StaffMemberResponse>> Handle(
        GetStaffMemberByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
        }

        if (_currentUser != null)
        {
            if (_currentUser.TenantId.HasValue)
            {
                if (entity.TenantId != _currentUser.TenantId)
                {
                    return Error.Forbidden(
                        ErrorCodes.TenantAccessDenied,
                        "Cross-tenant access forbidden."
                    );
                }
            }
            else if (!_currentUser.IsSuperAdmin)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }

        if (
            entity.HomeBranchId.HasValue
            && !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                _currentUser,
                entity.HomeBranchId.Value,
                ct
            )
        )
        {
            return Error.Forbidden("Access to this staff member's branch is not authorized.");
        }

        // 1. Resolve Home Branch Name
        string? homeBranchName = null;
        if (entity.HomeBranchId.HasValue && entity.TenantId.HasValue && _branchReader != null)
        {
            var branchResult = await _branchReader.GetByIdAsync(
                entity.TenantId.Value,
                entity.HomeBranchId.Value,
                ct
            );
            if (branchResult.IsSuccess && !string.IsNullOrWhiteSpace(branchResult.Value.Name))
            {
                homeBranchName = branchResult.Value.Name;
            }
        }

        // 2. Resolve Primary Department Name
        string? primaryDepartmentName = null;
        string? primaryDepartmentCode = null;
        string? primaryDepartmentNameEn = null;
        string? primaryDepartmentNameAr = null;
        if (
            entity.PrimaryDepartmentId.HasValue
            && entity.TenantId.HasValue
            && _departmentReader != null
        )
        {
            var deptResult = await _departmentReader.GetByIdAsync(
                entity.TenantId.Value,
                entity.PrimaryDepartmentId.Value,
                ct
            );
            if (deptResult.IsSuccess && deptResult.Value != null)
            {
                var dept = deptResult.Value;
                primaryDepartmentCode = dept.Code;
                primaryDepartmentNameEn = dept.NameEn;
                primaryDepartmentNameAr = dept.NameAr;
                var resolvedName = !string.IsNullOrWhiteSpace(dept.NameEn)
                    ? dept.NameEn
                    : dept.Name;
                if (!string.IsNullOrWhiteSpace(resolvedName))
                {
                    primaryDepartmentName = resolvedName;
                }
            }
        }

        // 3. Resolve Additional Department Names
        var additionalDepartmentNames = new List<string>();
        if (
            entity.AdditionalDepartmentIds != null
            && entity.AdditionalDepartmentIds.Count > 0
            && entity.TenantId.HasValue
            && _departmentReader != null
        )
        {
            foreach (var deptId in entity.AdditionalDepartmentIds)
            {
                var deptResult = await _departmentReader.GetByIdAsync(
                    entity.TenantId.Value,
                    deptId,
                    ct
                );
                if (deptResult.IsSuccess && deptResult.Value != null)
                {
                    var resolvedName = !string.IsNullOrWhiteSpace(deptResult.Value.NameEn)
                        ? deptResult.Value.NameEn
                        : deptResult.Value.Name;
                    if (!string.IsNullOrWhiteSpace(resolvedName))
                    {
                        additionalDepartmentNames.Add(resolvedName);
                    }
                }
            }
        }

        // 4. Resolve Job Title (derive from JobDefinition if entity.JobTitle is unpopulated)
        var jobTitle = entity.JobTitle;
        if (
            string.IsNullOrWhiteSpace(jobTitle)
            && entity.JobDefinitionId.HasValue
            && _jobDefinitionRepository != null
        )
        {
            var jobDef = await _jobDefinitionRepository.GetByIdAsync(
                entity.JobDefinitionId.Value,
                ct
            );
            if (jobDef != null && !string.IsNullOrWhiteSpace(jobDef.Title))
            {
                jobTitle = jobDef.Title;
            }
        }

        // 5. Resolve Job Grade Label
        string? jobGradeLabel = null;
        if (entity.JobGradeId.HasValue && _jobGradeRepository != null)
        {
            var grade = await _jobGradeRepository.GetByIdAsync(entity.JobGradeId.Value, ct);
            if (grade != null && !string.IsNullOrWhiteSpace(grade.Label))
            {
                jobGradeLabel = grade.Label;
            }
        }

        // 6. Resolve Direct Manager Name
        string? directManagerName = null;
        if (entity.DirectManagerId.HasValue)
        {
            var manager = await _repository.GetByIdAsync(entity.DirectManagerId.Value, ct);
            if (manager != null && !manager.IsDeleted)
            {
                directManagerName = manager.DisplayName;
            }
        }

        return new StaffMemberResponse(
            _idEncryption.Encrypt(entity.Id),
            entity.IdentityUserId.HasValue
                ? _idEncryption.Encrypt(entity.IdentityUserId.Value)
                : null,
            entity.EmployeeCode,
            entity.FirstName,
            entity.LastName,
            entity.Email,
            entity.Phone,
            jobTitle,
            entity.HireDate,
            entity.HomeBranchId.HasValue ? _idEncryption.Encrypt(entity.HomeBranchId.Value) : null,
            entity.PrimaryDepartmentId.HasValue
                ? _idEncryption.Encrypt(entity.PrimaryDepartmentId.Value)
                : null,
            entity.AdditionalDepartmentIds.Select(deptId => _idEncryption.Encrypt(deptId)).ToList(),
            entity.JobDefinitionId.HasValue
                ? _idEncryption.Encrypt(entity.JobDefinitionId.Value)
                : null,
            entity.JobGradeId.HasValue ? _idEncryption.Encrypt(entity.JobGradeId.Value) : null,
            entity.DirectManagerId.HasValue
                ? _idEncryption.Encrypt(entity.DirectManagerId.Value)
                : null,
            entity.Status,
            entity.IsActive,
            entity.CreatedAt,
            entity.ModifiedAt,
            entity.EndDate,
            entity.TerminationReason,
            entity.TerminationNotes,
            entity.ProbationStartDate,
            entity.ProbationEndDate,
            entity.ProbationOutcome,
            entity.ProbationNotes,
            homeBranchName,
            FullName: entity.FullName,
            PrimaryDepartmentName: primaryDepartmentName,
            AdditionalDepartmentNames: additionalDepartmentNames,
            JobGradeLabel: jobGradeLabel,
            DirectManagerName: directManagerName,
            PrimaryDepartmentCode: primaryDepartmentCode,
            PrimaryDepartmentNameEn: primaryDepartmentNameEn,
            PrimaryDepartmentNameAr: primaryDepartmentNameAr,
            RowVersion: BitConverter.GetBytes(
                (entity.ModifiedAt ?? entity.CreatedAt).ToUniversalTime().Ticks
            )
        );
    }
}

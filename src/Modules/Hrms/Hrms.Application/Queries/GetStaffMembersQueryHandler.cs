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
/// Handler for GetStaffMembersQuery (Employee Directory)
/// </summary>
public sealed class GetStaffMembersQueryHandler
    : IRequestHandler<GetStaffMembersQuery, Result<PagedResult<StaffMemberListResponse>>>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IJobDefinitionRepository? _jobDefinitionRepository;
    private readonly IJobGradeRepository? _jobGradeRepository;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly ICurrentUser? _currentUser;

    public GetStaffMembersQueryHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _scopeResolver = scopeResolver;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<StaffMemberListResponse>>> Handle(
        GetStaffMembersQuery request,
        CancellationToken ct
    )
    {
        Guid? homeBranchGuid = null;
        if (!string.IsNullOrWhiteSpace(request.HomeBranchId))
        {
            homeBranchGuid = _idEncryption.TryDecrypt(request.HomeBranchId);
            if (!homeBranchGuid.HasValue || homeBranchGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid home branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    homeBranchGuid.Value,
                    ct
                )
            )
            {
                return Error.Forbidden("Access to staff members in this branch is not authorized.");
            }
        }

        Guid? primaryDeptGuid = null;
        if (!string.IsNullOrWhiteSpace(request.PrimaryDepartmentId))
        {
            primaryDeptGuid = _idEncryption.TryDecrypt(request.PrimaryDepartmentId);
            if (!primaryDeptGuid.HasValue || primaryDeptGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid primary department filter identifier."
                );
            }
        }

        var restrictedFields = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("staff-members", ct)
            : null;

        var effectiveSortBy = request.SortBy;
        var effectiveSortDirection = request.SortDirection;
        var includeFullName = true;
        var includeFirstName = true;
        var includeLastName = true;
        var includeEmployeeCode = true;
        var includeEmail = true;

        if (restrictedFields is { Count: > 0 })
        {
            includeFullName = !restrictedFields.Contains(
                "FullName",
                StringComparer.OrdinalIgnoreCase
            );
            includeFirstName = !restrictedFields.Contains(
                "FirstName",
                StringComparer.OrdinalIgnoreCase
            );
            includeLastName = !restrictedFields.Contains(
                "LastName",
                StringComparer.OrdinalIgnoreCase
            );
            includeEmployeeCode = !restrictedFields.Contains(
                "EmployeeCode",
                StringComparer.OrdinalIgnoreCase
            );
            includeEmail = !restrictedFields.Contains("Email", StringComparer.OrdinalIgnoreCase);

            var normalizedSort = request.SortBy?.Trim().ToLowerInvariant();
            var isSortRestricted = normalizedSort switch
            {
                "employeecode" => !includeEmployeeCode,
                "fullname" or "name" => !includeFullName || !includeFirstName || !includeLastName,
                "firstname" => !includeFirstName,
                "lastname" => !includeLastName,
                "email" => !includeEmail,
                "jobtitle" => restrictedFields.Contains(
                    "JobTitle",
                    StringComparer.OrdinalIgnoreCase
                ),
                "hiredate" => restrictedFields.Contains(
                    "HireDate",
                    StringComparer.OrdinalIgnoreCase
                ),
                "phone" => restrictedFields.Contains("Phone", StringComparer.OrdinalIgnoreCase),
                "status" => restrictedFields.Contains("Status", StringComparer.OrdinalIgnoreCase),
                _ => false,
            };

            if (isSortRestricted)
            {
                effectiveSortBy = null;
                effectiveSortDirection = null;
            }
        }

        var hasRestrictedSearchCol =
            !includeFullName
            || !includeFirstName
            || !includeLastName
            || !includeEmployeeCode
            || !includeEmail;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && !includeFullName
            && !includeFirstName
            && !includeLastName
            && !includeEmployeeCode
            && !includeEmail
        )
        {
            return new PagedResult<StaffMemberListResponse>(
                Array.Empty<StaffMemberListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var (shortCircuitEmpty, allowedBranchIds, postFilterFallback) = homeBranchGuid.HasValue
            ? (false, null, false)
            : await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _scopeResolver,
                _currentUser,
                _repository.GetDistinctHomeBranchIdsAsync,
                ct
            );

        if (shortCircuitEmpty)
        {
            return new PagedResult<StaffMemberListResponse>(
                Array.Empty<StaffMemberListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var (items, totalCount) =
            allowedBranchIds is not null
                ? await _repository.GetScopedPagedByBranchesAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    allowedBranchIds,
                    primaryDeptGuid,
                    request.Status,
                    effectiveSortBy,
                    effectiveSortDirection,
                    includeFullName,
                    includeFirstName,
                    includeLastName,
                    includeEmployeeCode,
                    includeEmail,
                    ct
                )
            : (!string.IsNullOrWhiteSpace(request.Search) && hasRestrictedSearchCol)
                ? await _repository.GetScopedPagedFilteredAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    homeBranchGuid,
                    primaryDeptGuid,
                    request.Status,
                    effectiveSortBy,
                    effectiveSortDirection,
                    includeFullName,
                    includeFirstName,
                    includeLastName,
                    includeEmployeeCode,
                    includeEmail,
                    ct
                )
            : await _repository.GetScopedPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                homeBranchGuid,
                primaryDeptGuid,
                request.Status,
                effectiveSortBy,
                effectiveSortDirection,
                ct
            );

        if (postFilterFallback && items.Count > 0)
        {
            var candidateBranches = items
                .Where(x => x.HomeBranchId.HasValue)
                .Select(x => x.HomeBranchId!.Value);
            var allowed = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowed is not null)
            {
                items = items
                    .Where(x => x.HomeBranchId.HasValue && allowed.Contains(x.HomeBranchId.Value))
                    .ToList();
                totalCount = items.Count;
            }
        }

        var branchNames = new Dictionary<Guid, string>();
        if (_branchReader != null)
        {
            var branchGuids = items
                .Where(x => x.HomeBranchId.HasValue && x.TenantId.HasValue)
                .Select(x => (TenantId: x.TenantId!.Value, BranchId: x.HomeBranchId!.Value))
                .Distinct()
                .ToList();

            foreach (var (tenantId, branchId) in branchGuids)
            {
                var branchResult = await _branchReader.GetByIdAsync(tenantId, branchId, ct);
                if (branchResult.IsSuccess && !string.IsNullOrWhiteSpace(branchResult.Value.Name))
                {
                    branchNames[branchId] = branchResult.Value.Name;
                }
            }
        }

        var departmentDetails = new Dictionary<Guid, DepartmentSummary>();
        if (_departmentReader != null)
        {
            var deptGroups = items
                .Where(x =>
                    x.PrimaryDepartmentId.HasValue
                    && x.TenantId.HasValue
                    && x.TenantId.Value != Guid.Empty
                )
                .GroupBy(x => x.TenantId!.Value)
                .ToList();

            foreach (var group in deptGroups)
            {
                var ids = group.Select(x => x.PrimaryDepartmentId!.Value).Distinct().ToList();
                var batched = await _departmentReader.GetByIdsAsync(group.Key, ids, ct);
                if (batched is { Count: > 0 })
                {
                    foreach (var kvp in batched)
                    {
                        if (kvp.Value != null)
                        {
                            departmentDetails[kvp.Key] = kvp.Value;
                        }
                    }
                }
                else
                {
                    foreach (var deptId in ids)
                    {
                        var deptResult = await _departmentReader.GetByIdAsync(
                            group.Key,
                            deptId,
                            ct
                        );
                        if (deptResult.IsSuccess && deptResult.Value != null)
                        {
                            departmentDetails[deptId] = deptResult.Value;
                        }
                    }
                }
            }
        }

        var jobTitles = new Dictionary<Guid, string>();
        if (_jobDefinitionRepository != null)
        {
            var jobDefIds = items
                .Where(x => string.IsNullOrWhiteSpace(x.JobTitle) && x.JobDefinitionId.HasValue)
                .Select(x => x.JobDefinitionId!.Value)
                .Distinct()
                .ToList();

            foreach (var defId in jobDefIds)
            {
                var jobDef = await _jobDefinitionRepository.GetByIdAsync(defId, ct);
                if (jobDef != null && !string.IsNullOrWhiteSpace(jobDef.Title))
                {
                    jobTitles[defId] = jobDef.Title;
                }
            }
        }

        var gradeLabels = new Dictionary<Guid, string>();
        if (_jobGradeRepository != null)
        {
            var gradeIds = items
                .Where(x => x.JobGradeId.HasValue)
                .Select(x => x.JobGradeId!.Value)
                .Distinct()
                .ToList();

            foreach (var gid in gradeIds)
            {
                var grade = await _jobGradeRepository.GetByIdAsync(gid, ct);
                if (grade != null && !string.IsNullOrWhiteSpace(grade.Label))
                {
                    gradeLabels[gid] = grade.Label;
                }
            }
        }

        var managerNames = new Dictionary<Guid, string>();
        var managerIds = items
            .Where(x => x.DirectManagerId.HasValue)
            .Select(x => x.DirectManagerId!.Value)
            .Distinct()
            .ToList();

        foreach (var mid in managerIds)
        {
            var mgr = await _repository.GetByIdAsync(mid, ct);
            if (mgr != null && !string.IsNullOrWhiteSpace(mgr.FullName))
            {
                managerNames[mid] = mgr.FullName;
            }
        }

        var dtos = items
            .Select(entity =>
            {
                var jobTitle = entity.JobTitle;
                if (
                    string.IsNullOrWhiteSpace(jobTitle)
                    && entity.JobDefinitionId.HasValue
                    && jobTitles.TryGetValue(entity.JobDefinitionId.Value, out var jt)
                )
                {
                    jobTitle = jt;
                }

                var bName =
                    entity.HomeBranchId.HasValue
                    && branchNames.TryGetValue(entity.HomeBranchId.Value, out var bn)
                        ? bn
                        : null;
                DepartmentSummary? dept = null;
                if (entity.PrimaryDepartmentId.HasValue)
                {
                    departmentDetails.TryGetValue(entity.PrimaryDepartmentId.Value, out dept);
                }
                var dName =
                    dept != null
                        ? (
                            !string.IsNullOrWhiteSpace(dept.NameEn)
                                ? dept.NameEn
                                : (!string.IsNullOrWhiteSpace(dept.Name) ? dept.Name : null)
                        )
                        : null;
                var dCode = dept?.Code;
                var dNameEn = dept?.NameEn;
                var dNameAr = dept?.NameAr;
                var gLabel =
                    entity.JobGradeId.HasValue
                    && gradeLabels.TryGetValue(entity.JobGradeId.Value, out var gl)
                        ? gl
                        : null;
                var mName =
                    entity.DirectManagerId.HasValue
                    && managerNames.TryGetValue(entity.DirectManagerId.Value, out var mn)
                        ? mn
                        : null;

                return new StaffMemberListResponse(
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
                    entity.HomeBranchId.HasValue
                        ? _idEncryption.Encrypt(entity.HomeBranchId.Value)
                        : null,
                    entity.PrimaryDepartmentId.HasValue
                        ? _idEncryption.Encrypt(entity.PrimaryDepartmentId.Value)
                        : null,
                    entity.JobDefinitionId.HasValue
                        ? _idEncryption.Encrypt(entity.JobDefinitionId.Value)
                        : null,
                    entity.JobGradeId.HasValue
                        ? _idEncryption.Encrypt(entity.JobGradeId.Value)
                        : null,
                    entity.DirectManagerId.HasValue
                        ? _idEncryption.Encrypt(entity.DirectManagerId.Value)
                        : null,
                    entity.Status,
                    entity.IsActive,
                    entity.CreatedAt,
                    entity.ModifiedAt,
                    entity.EndDate,
                    bName,
                    FullName: entity.FullName,
                    PrimaryDepartmentName: dName,
                    JobGradeLabel: gLabel,
                    DirectManagerName: mName,
                    PrimaryDepartmentCode: dCode,
                    PrimaryDepartmentNameEn: dNameEn,
                    PrimaryDepartmentNameAr: dNameAr,
                    ProbationStartDate: entity.ProbationStartDate,
                    ProbationEndDate: entity.ProbationEndDate,
                    ProbationOutcome: entity.ProbationOutcome
                );
            })
            .ToList();

        return new PagedResult<StaffMemberListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

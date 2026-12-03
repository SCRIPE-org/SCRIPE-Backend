using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetStaffMemberHistoryQueryHandler
    : IRequestHandler<
        GetStaffMemberHistoryQuery,
        Result<IReadOnlyList<EmploymentLifecycleChangeResponse>>
    >
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IJobDefinitionRepository? _jobDefinitionRepository;
    private readonly IJobGradeRepository? _jobGradeRepository;

    public GetStaffMemberHistoryQueryHandler(
        IStaffMemberRepository staffRepository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null
    )
    {
        _staffRepository = staffRepository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
    }

    public async Task<Result<IReadOnlyList<EmploymentLifecycleChangeResponse>>> Handle(
        GetStaffMemberHistoryQuery request,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (staffId is null || staffId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null || staff.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("staffMember") }]
            );
        }

        var tenantId = _currentUser.TenantId;
        if (tenantId.HasValue && staff.TenantId.HasValue && staff.TenantId.Value != tenantId.Value)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var effectiveTenantId = staff.TenantId ?? tenantId;
        var rawHistoryEntities = await _lifecycleRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        IReadOnlyList<Domain.Entities.EmploymentLifecycleChange> historyEntities;
        if (
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
        )
        {
            historyEntities = rawHistoryEntities;
        }
        else
        {
            var descending = SortCriteriaHelper.IsDescending(request.SortDirection);
            IOrderedEnumerable<Domain.Entities.EmploymentLifecycleChange> orderedHistory =
                SortCriteriaHelper.NormalizeKey(request.SortBy) switch
                {
                    "effectivedate" => descending
                        ? rawHistoryEntities.OrderByDescending(e => e.EffectiveDate)
                        : rawHistoryEntities.OrderBy(e => e.EffectiveDate),
                    "changetype" => descending
                        ? rawHistoryEntities.OrderByDescending(
                            e => e.ChangeType,
                            StringComparer.OrdinalIgnoreCase
                        )
                        : rawHistoryEntities.OrderBy(
                            e => e.ChangeType,
                            StringComparer.OrdinalIgnoreCase
                        ),
                    "createdat" => descending
                        ? rawHistoryEntities.OrderByDescending(e => e.CreatedAt)
                        : rawHistoryEntities.OrderBy(e => e.CreatedAt),
                    _ => rawHistoryEntities
                        .OrderByDescending(e => e.EffectiveDate)
                        .ThenByDescending(e => e.CreatedAt),
                };
            historyEntities = orderedHistory.ThenBy(e => e.Id).ToList();
        }

        var branchCache = new Dictionary<Guid, string?>();
        var deptCache = new Dictionary<Guid, DepartmentSummary?>();
        var jobDefCache = new Dictionary<Guid, string?>();
        var jobGradeCache = new Dictionary<Guid, string?>();
        var managerCache = new Dictionary<Guid, string?>();

        async Task<string?> ResolveBranchName(Guid? branchId)
        {
            if (!branchId.HasValue || !effectiveTenantId.HasValue || _branchReader is null)
                return null;
            if (branchCache.TryGetValue(branchId.Value, out var cached))
                return cached;
            var res = await _branchReader.GetByIdAsync(effectiveTenantId.Value, branchId.Value, ct);
            var val =
                res.IsSuccess && !string.IsNullOrWhiteSpace(res.Value.Name) ? res.Value.Name : null;
            branchCache[branchId.Value] = val;
            return val;
        }

        async Task<DepartmentSummary?> ResolveDept(Guid? deptId)
        {
            if (!deptId.HasValue || !effectiveTenantId.HasValue || _departmentReader is null)
                return null;
            if (deptCache.TryGetValue(deptId.Value, out var cached))
                return cached;
            var res = await _departmentReader.GetByIdAsync(
                effectiveTenantId.Value,
                deptId.Value,
                ct
            );
            var val = res.IsSuccess ? res.Value : null;
            deptCache[deptId.Value] = val;
            return val;
        }

        async Task<string?> ResolveJobTitle(Guid? jobDefId)
        {
            if (!jobDefId.HasValue || _jobDefinitionRepository is null)
                return null;
            if (jobDefCache.TryGetValue(jobDefId.Value, out var cached))
                return cached;
            var def = await _jobDefinitionRepository.GetByIdAsync(jobDefId.Value, ct);
            var val = def != null && !string.IsNullOrWhiteSpace(def.Title) ? def.Title : null;
            jobDefCache[jobDefId.Value] = val;
            return val;
        }

        async Task<string?> ResolveJobGrade(Guid? gradeId)
        {
            if (!gradeId.HasValue || _jobGradeRepository is null)
                return null;
            if (jobGradeCache.TryGetValue(gradeId.Value, out var cached))
                return cached;
            var grade = await _jobGradeRepository.GetByIdAsync(gradeId.Value, ct);
            var val = grade != null && !string.IsNullOrWhiteSpace(grade.Label) ? grade.Label : null;
            jobGradeCache[gradeId.Value] = val;
            return val;
        }

        async Task<string?> ResolveManager(Guid? mgrId)
        {
            if (!mgrId.HasValue)
                return null;
            if (managerCache.TryGetValue(mgrId.Value, out var cached))
                return cached;
            var mgr = await _staffRepository.GetByIdAsync(mgrId.Value, ct);
            var val = mgr != null && !mgr.IsDeleted ? mgr.DisplayName : null;
            managerCache[mgrId.Value] = val;
            return val;
        }

        var dtos = new List<EmploymentLifecycleChangeResponse>(historyEntities.Count);
        foreach (var e in historyEntities)
        {
            var mapped = e.ToResponse(_ids);
            var meta = new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["employeeCode"] = staff.EmployeeCode,
            };

            if (
                !string.IsNullOrWhiteSpace(staff.JobTitle)
                && string.Equals(e.ChangeType, "Hire", StringComparison.OrdinalIgnoreCase)
            )
            {
                meta["jobTitle"] = staff.JobTitle;
            }

            var prevBranch = await ResolveBranchName(e.PreviousHomeBranchId);
            var newBranch = await ResolveBranchName(e.NewHomeBranchId);
            if (!string.IsNullOrWhiteSpace(prevBranch))
                meta["previousBranchName"] = prevBranch;
            if (!string.IsNullOrWhiteSpace(newBranch))
                meta["newBranchName"] = newBranch;

            var prevDept = await ResolveDept(e.PreviousPrimaryDepartmentId);
            var newDept = await ResolveDept(e.NewPrimaryDepartmentId);
            if (prevDept != null)
            {
                meta["previousDepartmentNameEn"] = !string.IsNullOrWhiteSpace(prevDept.NameEn)
                    ? prevDept.NameEn
                    : prevDept.Name;
                meta["previousDepartmentNameAr"] = !string.IsNullOrWhiteSpace(prevDept.NameAr)
                    ? prevDept.NameAr
                    : prevDept.Name;
            }
            if (newDept != null)
            {
                meta["newDepartmentNameEn"] = !string.IsNullOrWhiteSpace(newDept.NameEn)
                    ? newDept.NameEn
                    : newDept.Name;
                meta["newDepartmentNameAr"] = !string.IsNullOrWhiteSpace(newDept.NameAr)
                    ? newDept.NameAr
                    : newDept.Name;
            }

            var prevJob = await ResolveJobTitle(e.PreviousJobDefinitionId);
            var newJob = await ResolveJobTitle(e.NewJobDefinitionId);
            if (!string.IsNullOrWhiteSpace(prevJob))
                meta["previousJobTitle"] = prevJob;
            if (!string.IsNullOrWhiteSpace(newJob))
                meta["newJobTitle"] = newJob;

            var prevGrade = await ResolveJobGrade(e.PreviousJobGradeId);
            var newGrade = await ResolveJobGrade(e.NewJobGradeId);
            if (!string.IsNullOrWhiteSpace(prevGrade))
                meta["previousJobGrade"] = prevGrade;
            if (!string.IsNullOrWhiteSpace(newGrade))
                meta["newJobGrade"] = newGrade;

            var prevMgr = await ResolveManager(e.PreviousDirectManagerId);
            var newMgr = await ResolveManager(e.NewDirectManagerId);
            if (!string.IsNullOrWhiteSpace(prevMgr))
                meta["previousManagerName"] = prevMgr;
            if (!string.IsNullOrWhiteSpace(newMgr))
                meta["newManagerName"] = newMgr;

            dtos.Add(mapped with { Metadata = meta });
        }

        return Result.Success<IReadOnlyList<EmploymentLifecycleChangeResponse>>(dtos);
    }
}

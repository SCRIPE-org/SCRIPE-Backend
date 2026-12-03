using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Get Candidates (Paged)
// ═══════════════════════════════════════════════════════════════════════════

public sealed record GetCandidatesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    CandidateStatus? Status = null,
    string? IntendedBranchId = null,
    string? IntendedDepartmentId = null,
    string? JobDefinitionId = null,
    string? Source = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<CandidateListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCandidatesQueryHandler
    : IRequestHandler<GetCandidatesQuery, Result<PagedResult<CandidateListResponse>>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IJobDefinitionRepository? _jobDefinitionRepository;
    private readonly IJobGradeRepository? _jobGradeRepository;
    private readonly IStaffMemberRepository? _staffMemberRepository;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly ICurrentUser? _currentUser;

    public GetCandidatesQueryHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        IStaffMemberRepository? staffMemberRepository = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        ICurrentUser? currentUser = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _staffMemberRepository = staffMemberRepository;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _scopeResolver = scopeResolver;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<CandidateListResponse>>> Handle(
        GetCandidatesQuery request,
        CancellationToken ct
    )
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrWhiteSpace(request.IntendedBranchId))
        {
            branchGuid = _idEncryption.TryDecrypt(request.IntendedBranchId);
            if (!branchGuid.HasValue || branchGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid intended branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchGuid.Value,
                    ct
                )
            )
            {
                return Error.Forbidden("Access to candidates in this branch is not authorized.");
            }
        }

        Guid? departmentGuid = null;
        if (!string.IsNullOrWhiteSpace(request.IntendedDepartmentId))
        {
            departmentGuid = _idEncryption.TryDecrypt(request.IntendedDepartmentId);
            if (!departmentGuid.HasValue || departmentGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid intended department filter identifier."
                );
            }
        }

        Guid? jobDefGuid = null;
        if (!string.IsNullOrWhiteSpace(request.JobDefinitionId))
        {
            jobDefGuid = _idEncryption.TryDecrypt(request.JobDefinitionId);
            if (!jobDefGuid.HasValue || jobDefGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid job definition filter identifier."
                );
            }
        }

        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var page = Math.Max(request.Page, 1);

        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("candidates", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Source)
            && restricted is not null
            && restricted.Contains("Source", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<CandidateListResponse>(
                Array.Empty<CandidateListResponse>(),
                0,
                page,
                pageSize
            );
        }

        var includeFullName =
            restricted is null
            || !restricted.Contains("FullName", StringComparer.OrdinalIgnoreCase);
        var includeCandidateCode =
            restricted is null
            || !restricted.Contains("CandidateCode", StringComparer.OrdinalIgnoreCase);
        var includeEmail =
            restricted is null || !restricted.Contains("Email", StringComparer.OrdinalIgnoreCase);
        var includePhone =
            restricted is null || !restricted.Contains("Phone", StringComparer.OrdinalIgnoreCase);
        var includeAppliedJobTitle =
            restricted is null
            || !restricted.Contains("AppliedJobTitle", StringComparer.OrdinalIgnoreCase);

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && !includeFullName
            && !includeCandidateCode
            && !includeEmail
            && !includePhone
            && !includeAppliedJobTitle
        )
        {
            return new PagedResult<CandidateListResponse>(
                Array.Empty<CandidateListResponse>(),
                0,
                page,
                pageSize
            );
        }

        var (shortCircuitEmpty, allowedBranchIds, postFilterFallback) = branchGuid.HasValue
            ? (false, null, false)
            : await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _scopeResolver,
                _currentUser,
                _candidateRepository.GetDistinctIntendedBranchIdsAsync,
                ct
            );

        if (shortCircuitEmpty)
        {
            return new PagedResult<CandidateListResponse>(
                Array.Empty<CandidateListResponse>(),
                0,
                page,
                pageSize
            );
        }

        var hasRestrictedSearch =
            !includeFullName
            || !includeCandidateCode
            || !includeEmail
            || !includePhone
            || !includeAppliedJobTitle;
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            restricted,
            "email",
            "phone"
        );
        var effectiveSortDirection =
            effectiveSortBy is null && !string.IsNullOrWhiteSpace(request.SortBy)
                ? null
                : request.SortDirection;

        var (items, totalCount) =
            (
                !string.IsNullOrWhiteSpace(effectiveSortBy)
                || !string.IsNullOrWhiteSpace(effectiveSortDirection)
            )
                ? await _candidateRepository.GetPagedSortedAsync(
                    page,
                    pageSize,
                    request.Search,
                    request.Status,
                    branchGuid,
                    allowedBranchIds,
                    departmentGuid,
                    jobDefGuid,
                    request.Source,
                    includeFullName,
                    includeCandidateCode,
                    includeEmail,
                    includePhone,
                    includeAppliedJobTitle,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
            : allowedBranchIds is not null
                ? await _candidateRepository.GetPagedByBranchesAsync(
                    page,
                    pageSize,
                    request.Search,
                    request.Status,
                    allowedBranchIds,
                    departmentGuid,
                    jobDefGuid,
                    request.Source,
                    includeFullName,
                    includeCandidateCode,
                    includeEmail,
                    includePhone,
                    includeAppliedJobTitle,
                    ct
                )
            : (!string.IsNullOrWhiteSpace(request.Search) && hasRestrictedSearch)
                ? await _candidateRepository.GetPagedFilteredAsync(
                    page,
                    pageSize,
                    request.Search,
                    request.Status,
                    branchGuid,
                    departmentGuid,
                    jobDefGuid,
                    request.Source,
                    includeFullName,
                    includeCandidateCode,
                    includeEmail,
                    includePhone,
                    includeAppliedJobTitle,
                    ct
                )
            : await _candidateRepository.GetPagedAsync(
                page,
                pageSize,
                request.Search,
                request.Status,
                branchGuid,
                departmentGuid,
                jobDefGuid,
                request.Source,
                ct
            );

        if (postFilterFallback && items.Count > 0)
        {
            var candidateBranches = items
                .Where(x => x.IntendedBranchId.HasValue)
                .Select(x => x.IntendedBranchId!.Value);
            var allowed = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowed is not null)
            {
                items = items
                    .Where(x =>
                        x.IntendedBranchId.HasValue && allowed.Contains(x.IntendedBranchId.Value)
                    )
                    .ToList();
                totalCount = items.Count;
            }
        }

        var projected = await CandidateProjectionHelper.BuildListResponsesAsync(
            items,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _staffMemberRepository,
            ct
        );

        return new PagedResult<CandidateListResponse>(projected, totalCount, page, pageSize);
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Get Candidate By ID
// ═══════════════════════════════════════════════════════════════════════════

public sealed record GetCandidateByIdQuery(string Id)
    : IQuery<Result<CandidateResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCandidateByIdQueryHandler
    : IRequestHandler<GetCandidateByIdQuery, Result<CandidateResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly IJobDefinitionRepository? _jobDefinitionRepository;
    private readonly IJobGradeRepository? _jobGradeRepository;
    private readonly IStaffMemberRepository? _staffMemberRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetCandidateByIdQueryHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        IStaffMemberRepository? staffMemberRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _staffMemberRepository = staffMemberRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CandidateResponse>> Handle(
        GetCandidateByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null || id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var candidate =
            await _candidateRepository.GetDetailedByIdAsync(id.Value, ct)
            ?? await _candidateRepository.GetByIdAsync(id.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            candidate.IntendedBranchId.HasValue
            && !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                _currentUser,
                candidate.IntendedBranchId.Value,
                ct
            )
        )
        {
            return Error.Forbidden("Access to this candidate's branch is not authorized.");
        }

        var includeInterviews =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("interviews.view")
            || _currentUser.HasPermission("interviews.manage")
            || _currentUser.HasPermission("candidates.view");

        return await CandidateProjectionHelper.BuildDetailResponseAsync(
            candidate,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _staffMemberRepository,
            ct,
            includeInterviews
        );
    }
}

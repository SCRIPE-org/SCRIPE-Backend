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
    string? Source = null
) : IQuery<Result<PagedResult<CandidateListResponse>>>;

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

    public GetCandidatesQueryHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        IStaffMemberRepository? staffMemberRepository = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null)
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _staffMemberRepository = staffMemberRepository;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<CandidateListResponse>>> Handle(
        GetCandidatesQuery request,
        CancellationToken ct)
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrWhiteSpace(request.IntendedBranchId))
        {
            branchGuid = _idEncryption.TryDecrypt(request.IntendedBranchId);
            if (!branchGuid.HasValue || branchGuid.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid intended branch filter identifier.");
            }
        }

        Guid? departmentGuid = null;
        if (!string.IsNullOrWhiteSpace(request.IntendedDepartmentId))
        {
            departmentGuid = _idEncryption.TryDecrypt(request.IntendedDepartmentId);
            if (!departmentGuid.HasValue || departmentGuid.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid intended department filter identifier.");
            }
        }

        Guid? jobDefGuid = null;
        if (!string.IsNullOrWhiteSpace(request.JobDefinitionId))
        {
            jobDefGuid = _idEncryption.TryDecrypt(request.JobDefinitionId);
            if (!jobDefGuid.HasValue || jobDefGuid.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid job definition filter identifier.");
            }
        }

        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var page = Math.Max(request.Page, 1);

        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("candidates", ct)
            : null;

        if (!string.IsNullOrWhiteSpace(request.Source) &&
            restricted is not null &&
            restricted.Contains("Source", StringComparer.OrdinalIgnoreCase))
        {
            return new PagedResult<CandidateListResponse>(
                Array.Empty<CandidateListResponse>(),
                0,
                page,
                pageSize);
        }

        var includeFullName = restricted is null || !restricted.Contains("FullName", StringComparer.OrdinalIgnoreCase);
        var includeCandidateCode = restricted is null || !restricted.Contains("CandidateCode", StringComparer.OrdinalIgnoreCase);
        var includeEmail = restricted is null || !restricted.Contains("Email", StringComparer.OrdinalIgnoreCase);
        var includePhone = restricted is null || !restricted.Contains("Phone", StringComparer.OrdinalIgnoreCase);
        var includeAppliedJobTitle = restricted is null || !restricted.Contains("AppliedJobTitle", StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(request.Search) &&
            !includeFullName && !includeCandidateCode && !includeEmail && !includePhone && !includeAppliedJobTitle)
        {
            return new PagedResult<CandidateListResponse>(
                Array.Empty<CandidateListResponse>(),
                0,
                page,
                pageSize);
        }

        var hasRestrictedSearch = !includeFullName || !includeCandidateCode || !includeEmail || !includePhone || !includeAppliedJobTitle;
        var (items, totalCount) = (!string.IsNullOrWhiteSpace(request.Search) && hasRestrictedSearch)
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
                ct)
            : await _candidateRepository.GetPagedAsync(
                page,
                pageSize,
                request.Search,
                request.Status,
                branchGuid,
                departmentGuid,
                jobDefGuid,
                request.Source,
                ct);

        var projected = await CandidateProjectionHelper.BuildListResponsesAsync(
            items,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _staffMemberRepository,
            ct);

        return new PagedResult<CandidateListResponse>(projected, totalCount, page, pageSize);
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Get Candidate By ID
// ═══════════════════════════════════════════════════════════════════════════

public sealed record GetCandidateByIdQuery(string Id) : IQuery<Result<CandidateResponse>>;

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

    public GetCandidateByIdQueryHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        IJobDefinitionRepository? jobDefinitionRepository = null,
        IJobGradeRepository? jobGradeRepository = null,
        IStaffMemberRepository? staffMemberRepository = null)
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
    }

    public async Task<Result<CandidateResponse>> Handle(
        GetCandidateByIdQuery request,
        CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null || id == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l["entity.invalidId", new { entity = "Candidate" }]);
        }

        var candidate = await _candidateRepository.GetDetailedByIdAsync(id.Value, ct)
            ?? await _candidateRepository.GetByIdAsync(id.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        return await CandidateProjectionHelper.BuildDetailResponseAsync(
            candidate,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _staffMemberRepository,
            ct);
    }
}

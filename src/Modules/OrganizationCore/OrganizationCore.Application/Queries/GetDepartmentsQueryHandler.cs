using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetDepartmentsQuery
/// </summary>
public sealed class GetDepartmentsQueryHandler
    : IRequestHandler<GetDepartmentsQuery, Result<PagedResult<DepartmentListResponse>>>
{
    private readonly IDepartmentRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetDepartmentsQueryHandler(
        IDepartmentRepository repository,
        SecureIdMapper ids,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _idEncryption = idEncryption;
        _l = localizer;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PagedResult<DepartmentListResponse>>> Handle(
        GetDepartmentsQuery request,
        CancellationToken ct
    )
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(request.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(request.BranchId);
            if (branchId is null || branchId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("branch") }]
                );
            }

            if (_scopeResolver is null || _currentUser is null)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                );
            }

            if (!_currentUser.IsSystemProtectedAdmin)
            {
                if (
                    _currentUser.TenantId is not { } tid
                    || tid == Guid.Empty
                    || !await _scopeResolver.CanAccessBranchAsync(
                        tid,
                        branchId.Value,
                        "branches.scope-override",
                        ct
                    )
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.TenantAccessDenied,
                        _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                    );
                }
            }
        }

        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("departments", ct)
            : null;

        var includeName =
            restricted is null || !restricted.Contains("Name", StringComparer.OrdinalIgnoreCase);
        var includeNameEn =
            restricted is null || !restricted.Contains("NameEn", StringComparer.OrdinalIgnoreCase);
        var includeNameAr =
            restricted is null || !restricted.Contains("NameAr", StringComparer.OrdinalIgnoreCase);
        var includeCode =
            restricted is null || !restricted.Contains("Code", StringComparer.OrdinalIgnoreCase);

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && !includeName
            && !includeNameEn
            && !includeNameAr
            && !includeCode
        )
        {
            return new PagedResult<DepartmentListResponse>(
                Array.Empty<DepartmentListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        IReadOnlyCollection<Guid>? allowedBranchIds = null;
        var postFilterFallback = false;
        if (!branchId.HasValue)
        {
            if (_scopeResolver is null || _currentUser is null)
            {
                return new PagedResult<DepartmentListResponse>(
                    Array.Empty<DepartmentListResponse>(),
                    0,
                    request.Page,
                    request.PageSize
                );
            }

            if (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("branches.scope-override")
            )
            {
                if (_currentUser.TenantId is not { } tid || tid == Guid.Empty)
                {
                    return new PagedResult<DepartmentListResponse>(
                        Array.Empty<DepartmentListResponse>(),
                        0,
                        request.Page,
                        request.PageSize
                    );
                }

                var distinctBranches = await _repository.GetDistinctBranchIdsAsync(ct);
                if (distinctBranches is null)
                {
                    postFilterFallback = true;
                }
                else if (distinctBranches.Count > 0)
                {
                    var allowed = await _scopeResolver.GetAccessibleBranchIdsAsync(
                        tid,
                        distinctBranches,
                        "branches.scope-override",
                        ct
                    );
                    if (allowed.Count == 0)
                    {
                        return new PagedResult<DepartmentListResponse>(
                            Array.Empty<DepartmentListResponse>(),
                            0,
                            request.Page,
                            request.PageSize
                        );
                    }

                    if (allowed.Count < distinctBranches.Count)
                    {
                        allowedBranchIds = allowed;
                    }
                }
            }
        }

        var hasRestrictedSearch = !includeName || !includeNameEn || !includeNameAr || !includeCode;
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            restricted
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
                ? await _repository.GetPagedSortedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    branchId,
                    allowedBranchIds,
                    request.IsActive,
                    includeName,
                    includeNameEn,
                    includeNameAr,
                    includeCode,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
            : allowedBranchIds is not null
                ? await _repository.GetPagedByBranchesAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    allowedBranchIds,
                    request.IsActive,
                    includeName,
                    includeNameEn,
                    includeNameAr,
                    includeCode,
                    ct
                )
            : (!string.IsNullOrWhiteSpace(request.Search) && hasRestrictedSearch)
                ? await _repository.GetPagedFilteredAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    branchId,
                    request.IsActive,
                    includeName,
                    includeNameEn,
                    includeNameAr,
                    includeCode,
                    ct
                )
            : await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                branchId,
                request.IsActive,
                ct
            );

        if (
            postFilterFallback
            && items.Count > 0
            && _scopeResolver is not null
            && _currentUser?.TenantId is { } fallbackTid
        )
        {
            var candidateBranches = items.Select(i => i.BranchId).Distinct().ToList();
            var allowed = (
                await _scopeResolver.GetAccessibleBranchIdsAsync(
                    fallbackTid,
                    candidateBranches,
                    "branches.scope-override",
                    ct
                )
            ).ToHashSet();
            items = items.Where(i => allowed.Contains(i.BranchId)).ToList();
            totalCount = items.Count;
        }

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<DepartmentListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

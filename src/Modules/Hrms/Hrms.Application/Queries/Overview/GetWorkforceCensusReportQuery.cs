using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Overview;

public sealed record GetWorkforceCensusReportQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? BranchId = null,
    string? DepartmentId = null,
    string? Status = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<WorkforceCensusReportItemDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetWorkforceCensusReportQueryHandler
    : IRequestHandler<
        GetWorkforceCensusReportQuery,
        Result<PagedResult<WorkforceCensusReportItemDto>>
    >
{
    private readonly IHrmsOverviewRepository _overviewRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly ICurrentUser? _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetWorkforceCensusReportQueryHandler(
        IHrmsOverviewRepository overviewRepo,
        IIdEncryptionService idEncryption,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        ICurrentUser? currentUser = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _overviewRepo = overviewRepo;
        _idEncryption = idEncryption;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PagedResult<WorkforceCensusReportItemDto>>> Handle(
        GetWorkforceCensusReportQuery query,
        CancellationToken ct
    )
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrEmpty(query.BranchId))
        {
            branchGuid = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchGuid.HasValue || branchGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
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
                return Error.Forbidden(
                    "Access to workforce census in this branch is not authorized."
                );
            }
        }

        Guid? deptGuid = null;
        if (!string.IsNullOrEmpty(query.DepartmentId))
        {
            deptGuid = _idEncryption.TryDecrypt(query.DepartmentId);
            if (!deptGuid.HasValue || deptGuid.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid department filter identifier."
                );
            }
        }

        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var page = Math.Max(query.Page, 1);

        var restrictedFields = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("staff-members", ct)
            : null;

        var includeFullName =
            restrictedFields is null
            || !restrictedFields.Contains("FullName", StringComparer.OrdinalIgnoreCase);
        var includeFirstName =
            restrictedFields is null
            || !restrictedFields.Contains("FirstName", StringComparer.OrdinalIgnoreCase);
        var includeLastName =
            restrictedFields is null
            || !restrictedFields.Contains("LastName", StringComparer.OrdinalIgnoreCase);
        var includeEmployeeCode =
            restrictedFields is null
            || !restrictedFields.Contains("EmployeeCode", StringComparer.OrdinalIgnoreCase);

        if (
            !string.IsNullOrWhiteSpace(query.Search)
            && !includeFullName
            && !includeFirstName
            && !includeLastName
            && !includeEmployeeCode
        )
        {
            return Result<PagedResult<WorkforceCensusReportItemDto>>.Success(
                new PagedResult<WorkforceCensusReportItemDto>(
                    Array.Empty<WorkforceCensusReportItemDto>(),
                    0,
                    page,
                    pageSize
                )
            );
        }

        var (shortCircuitEmpty, allowedBranchIds, postFilterFallback) = branchGuid.HasValue
            ? (false, null, false)
            : await HrmsBranchScopeHelper.ResolveListBranchFilterAsync(
                _scopeResolver,
                _currentUser,
                _overviewRepo.GetDistinctStaffBranchIdsAsync,
                ct
            );

        if (shortCircuitEmpty)
        {
            return Result<PagedResult<WorkforceCensusReportItemDto>>.Success(
                new PagedResult<WorkforceCensusReportItemDto>(
                    Array.Empty<WorkforceCensusReportItemDto>(),
                    0,
                    page,
                    pageSize
                )
            );
        }

        var hasRestrictedSearch =
            !includeFullName || !includeFirstName || !includeLastName || !includeEmployeeCode;
        var extraBlocked = new List<string>();
        if (!includeFullName || !includeFirstName || !includeLastName)
            extraBlocked.Add("fullname");
        if (!includeEmployeeCode)
            extraBlocked.Add("employeecode");
        if (
            restrictedFields is not null
            && restrictedFields.Contains("IsActive", StringComparer.OrdinalIgnoreCase)
        )
            extraBlocked.Add("status");
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            query.SortBy,
            restrictedFields,
            extraBlocked.ToArray()
        );
        var effectiveSortDirection =
            effectiveSortBy is null && !string.IsNullOrWhiteSpace(query.SortBy)
                ? null
                : query.SortDirection;

        var (items, totalCount) =
            (
                !string.IsNullOrWhiteSpace(effectiveSortBy)
                || !string.IsNullOrWhiteSpace(effectiveSortDirection)
            )
                ? await _overviewRepo.GetWorkforceCensusSortedAsync(
                    page,
                    pageSize,
                    query.Search,
                    branchGuid,
                    allowedBranchIds,
                    deptGuid,
                    query.Status,
                    includeFullName,
                    includeFirstName,
                    includeLastName,
                    includeEmployeeCode,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
            : allowedBranchIds is not null
                ? await _overviewRepo.GetWorkforceCensusByBranchesAsync(
                    page,
                    pageSize,
                    query.Search,
                    allowedBranchIds,
                    deptGuid,
                    query.Status,
                    includeFullName,
                    includeFirstName,
                    includeLastName,
                    includeEmployeeCode,
                    ct
                )
            : (!string.IsNullOrWhiteSpace(query.Search) && hasRestrictedSearch)
                ? await _overviewRepo.GetWorkforceCensusFilteredAsync(
                    page,
                    pageSize,
                    query.Search,
                    branchGuid,
                    deptGuid,
                    query.Status,
                    includeFullName,
                    includeFirstName,
                    includeLastName,
                    includeEmployeeCode,
                    ct
                )
            : await _overviewRepo.GetWorkforceCensusAsync(
                page,
                pageSize,
                query.Search,
                branchGuid,
                deptGuid,
                query.Status,
                ct
            );

        if (postFilterFallback && items.Count > 0)
        {
            var candidateBranches = items
                .Where(i => i.HomeBranchId.HasValue)
                .Select(i => i.HomeBranchId!.Value);
            var allowed = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowed is not null)
            {
                items = items
                    .Where(i => i.HomeBranchId.HasValue && allowed.Contains(i.HomeBranchId.Value))
                    .ToList();
                totalCount = items.Count;
            }
        }

        var tenantId = _currentUser?.TenantId;

        var branchNames = new Dictionary<Guid, string>();
        if (_branchReader != null && tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            foreach (
                var bId in items
                    .Where(i => i.HomeBranchId.HasValue)
                    .Select(i => i.HomeBranchId!.Value)
                    .Distinct()
            )
            {
                var branchRes = await _branchReader.GetByIdAsync(tenantId.Value, bId, ct);
                if (branchRes.IsSuccess && !string.IsNullOrWhiteSpace(branchRes.Value?.Name))
                {
                    branchNames[bId] = branchRes.Value.Name;
                }
            }
        }

        var deptNames = new Dictionary<Guid, string>();
        if (_departmentReader != null && tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            var deptIds = items
                .Where(i => i.PrimaryDepartmentId.HasValue)
                .Select(i => i.PrimaryDepartmentId!.Value)
                .Distinct()
                .ToList();

            if (deptIds.Count > 0)
            {
                var batched = await _departmentReader.GetByIdsAsync(tenantId.Value, deptIds, ct);
                if (batched is { Count: > 0 })
                {
                    foreach (var (dId, summary) in batched)
                    {
                        var resolved = !string.IsNullOrWhiteSpace(summary.NameEn)
                            ? summary.NameEn
                            : summary.Name;
                        if (!string.IsNullOrWhiteSpace(resolved))
                        {
                            deptNames[dId] = resolved;
                        }
                    }
                }
                else
                {
                    foreach (var dId in deptIds)
                    {
                        var deptRes = await _departmentReader.GetByIdAsync(tenantId.Value, dId, ct);
                        if (deptRes.IsSuccess && deptRes.Value != null)
                        {
                            var resolved = !string.IsNullOrWhiteSpace(deptRes.Value.NameEn)
                                ? deptRes.Value.NameEn
                                : deptRes.Value.Name;
                            if (!string.IsNullOrWhiteSpace(resolved))
                            {
                                deptNames[dId] = resolved;
                            }
                        }
                    }
                }
            }
        }

        var dtos = items
            .Select(i => new WorkforceCensusReportItemDto(
                _idEncryption.Encrypt(i.StaffMemberId),
                i.EmployeeCode,
                !string.IsNullOrWhiteSpace(i.FullName)
                    ? i.FullName
                    : $"{i.FirstName} {i.LastName}".Trim(),
                i.JobTitle,
                i.JobGradeName,
                i.HomeBranchId.HasValue ? _idEncryption.Encrypt(i.HomeBranchId.Value) : null,
                i.PrimaryDepartmentId.HasValue
                    ? _idEncryption.Encrypt(i.PrimaryDepartmentId.Value)
                    : null,
                DateOnly.FromDateTime(i.HireDate),
                i.Status,
                i.HomeBranchId.HasValue
                && branchNames.TryGetValue(i.HomeBranchId.Value, out var bName)
                    ? bName
                    : null,
                i.PrimaryDepartmentId.HasValue
                && deptNames.TryGetValue(i.PrimaryDepartmentId.Value, out var dName)
                    ? dName
                    : null
            ))
            .ToList();

        var paged = new PagedResult<WorkforceCensusReportItemDto>(dtos, totalCount, page, pageSize);

        return Result<PagedResult<WorkforceCensusReportItemDto>>.Success(paged);
    }
}

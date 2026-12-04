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

public sealed record GetExpiringContractsReportQuery(
    int Page = 1,
    int PageSize = 20,
    int DaysAhead = 60,
    string? BranchId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<ExpiringContractReportItemDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetExpiringContractsReportQueryHandler
    : IRequestHandler<
        GetExpiringContractsReportQuery,
        Result<PagedResult<ExpiringContractReportItemDto>>
    >
{
    private readonly IHrmsOverviewRepository _overviewRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetExpiringContractsReportQueryHandler(
        IHrmsOverviewRepository overviewRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _overviewRepo = overviewRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<ExpiringContractReportItemDto>>> Handle(
        GetExpiringContractsReportQuery query,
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
                    "Access to expiring contracts report in this branch is not authorized."
                );
            }
        }

        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var page = Math.Max(query.Page, 1);
        var daysAhead = Math.Clamp(query.DaysAhead, 1, 365);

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
            return Result<PagedResult<ExpiringContractReportItemDto>>.Success(
                new PagedResult<ExpiringContractReportItemDto>(
                    Array.Empty<ExpiringContractReportItemDto>(),
                    0,
                    page,
                    pageSize
                )
            );
        }

        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("employment-contracts", ct)
            : null;
        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            query.SortBy,
            restricted,
            "basesalary"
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
                ? await _overviewRepo.GetExpiringContractsSortedAsync(
                    page,
                    pageSize,
                    daysAhead,
                    branchGuid,
                    allowedBranchIds,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
            : allowedBranchIds is not null
                ? await _overviewRepo.GetExpiringContractsByBranchesAsync(
                    page,
                    pageSize,
                    daysAhead,
                    allowedBranchIds,
                    ct
                )
            : await _overviewRepo.GetExpiringContractsAsync(
                page,
                pageSize,
                daysAhead,
                branchGuid,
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

        var dtos = items
            .Select(i => new ExpiringContractReportItemDto(
                _idEncryption.Encrypt(i.ContractId),
                i.ContractNumber,
                _idEncryption.Encrypt(i.StaffMemberId),
                $"{i.StaffFirstName} {i.StaffLastName}".Trim(),
                i.HomeBranchId.HasValue ? _idEncryption.Encrypt(i.HomeBranchId.Value) : null,
                i.ContractType,
                DateOnly.FromDateTime(i.StartDate),
                i.EndDate.HasValue ? DateOnly.FromDateTime(i.EndDate.Value) : null,
                i.DaysRemaining,
                i.Status
            ))
            .ToList();

        var paged = new PagedResult<ExpiringContractReportItemDto>(
            dtos,
            totalCount,
            page,
            pageSize
        );

        return Result<PagedResult<ExpiringContractReportItemDto>>.Success(paged);
    }
}

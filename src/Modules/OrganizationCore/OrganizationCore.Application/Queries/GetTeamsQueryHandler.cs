using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetTeamsQuery
/// </summary>
public sealed class GetTeamsQueryHandler
    : IRequestHandler<GetTeamsQuery, Result<PagedResult<TeamListResponse>>>
{
    private readonly ITeamRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetTeamsQueryHandler(
        ITeamRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PagedResult<TeamListResponse>>> Handle(
        GetTeamsQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("teams", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("Name", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<TeamListResponse>(
                Array.Empty<TeamListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            restricted
        );
        var effectiveSortDirection =
            effectiveSortBy is null && !string.IsNullOrWhiteSpace(request.SortBy)
                ? null
                : request.SortDirection;

        var (shortCircuitEmpty, allowedBranchIds, postFilterFallback) =
            await OrganizationBranchScopeHelper.ResolveListBranchFilterAsync(
                _scopeResolver,
                _currentUser,
                _repository.GetDistinctBranchIdsAsync,
                ct
            );

        if (shortCircuitEmpty)
        {
            return new PagedResult<TeamListResponse>(
                Array.Empty<TeamListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var (items, totalCount) =
            allowedBranchIds is not null
                ? await _repository.GetPagedByBranchesAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    allowedBranchIds,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
            : !string.IsNullOrWhiteSpace(effectiveSortBy)
            || !string.IsNullOrWhiteSpace(effectiveSortDirection)
                ? await _repository.GetPagedSortedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        if (postFilterFallback && items.Count > 0)
        {
            var candidateBranches = items
                .Where(i => i.DepartmentNavigation is not null)
                .Select(i => i.DepartmentNavigation.BranchId)
                .Distinct()
                .ToList();
            if (candidateBranches.Count > 0)
            {
                var allowed = await OrganizationBranchScopeHelper.ResolveAccessibleBranchesAsync(
                    _scopeResolver,
                    _currentUser,
                    candidateBranches,
                    ct
                );
                if (allowed is not null)
                {
                    items = items
                        .Where(i =>
                            i.DepartmentNavigation is not null
                            && allowed.Contains(i.DepartmentNavigation.BranchId)
                        )
                        .ToList();
                    totalCount = items.Count;
                }
            }
            else if (
                !await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                    _scopeResolver,
                    _currentUser,
                    ct
                )
            )
            {
                items = Array.Empty<OrganizationCore.Domain.Entities.Team>();
                totalCount = 0;
            }
        }

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<TeamListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

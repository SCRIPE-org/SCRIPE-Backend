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
/// Handler for GetSitesQuery
/// </summary>
public sealed class GetSitesQueryHandler
    : IRequestHandler<GetSitesQuery, Result<PagedResult<SiteListResponse>>>
{
    private readonly ISiteRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetSitesQueryHandler(
        ISiteRepository repository,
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

    public async Task<Result<PagedResult<SiteListResponse>>> Handle(
        GetSitesQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("sites", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("Name", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<SiteListResponse>(
                Array.Empty<SiteListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            restricted,
            "address"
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
            return new PagedResult<SiteListResponse>(
                Array.Empty<SiteListResponse>(),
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
            var allowed = await OrganizationBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                items.Select(i => i.BranchId),
                ct
            );
            if (allowed is not null)
            {
                items = items.Where(i => allowed.Contains(i.BranchId)).ToList();
                totalCount = items.Count;
            }
        }

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<SiteListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

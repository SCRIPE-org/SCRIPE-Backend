using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for GetFacilitiesQuery.
/// </summary>
public sealed class GetFacilitiesQueryHandler
    : IRequestHandler<GetFacilitiesQuery, Result<PagedResult<FacilityListResponse>>>
{
    private readonly IFacilityRepository _repository;
    private readonly SecureIdMapper _secureIds;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetFacilitiesQueryHandler"/> class.
    /// </summary>
    public GetFacilitiesQueryHandler(
        IFacilityRepository repository,
        SecureIdMapper secureIds,
        IOperationalScopeAccessResolver scope,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _secureIds = secureIds;
        _scope = scope;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the <see cref="GetFacilitiesQuery"/> request.
    /// </summary>
    public async Task<Result<PagedResult<FacilityListResponse>>> Handle(
        GetFacilitiesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? Guid.Empty;
        if (tenantId == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "A tenant context is required.");
        }

        var targetTuples = await _repository.GetAllTargetsAsync(tenantId, ct);
        var targets = targetTuples
            .Select(t => new OperationalScopeTarget(t.SiteId, t.FacilityId, t.ResourceId))
            .ToList();
        var allowedFacilityIds = await _scope.GetAccessibleFacilityIdsAsync(tenantId, targets, ct);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _repository.GetPagedAsync(
                    page,
                    pageSize,
                    request.Search,
                    allowedFacilityIds,
                    ct
                )
                : await _repository.GetPagedAsync(
                    page,
                    pageSize,
                    request.Search,
                    allowedFacilityIds,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = items.Select(x => x.ToListResponse(_secureIds)).ToList();
        return new PagedResult<FacilityListResponse>(dtos, totalCount, page, pageSize);
    }
}

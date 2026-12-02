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
/// Handler for GetVenueProfilesQuery.
/// </summary>
public sealed class GetVenueProfilesQueryHandler
    : IRequestHandler<GetVenueProfilesQuery, Result<PagedResult<VenueProfileListResponse>>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly SecureIdMapper _secureIds;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ISiteReader _siteReader;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetVenueProfilesQueryHandler"/> class.
    /// </summary>
    public GetVenueProfilesQueryHandler(
        IVenueProfileRepository repository,
        SecureIdMapper secureIds,
        IOperationalScopeAccessResolver scope,
        ISiteReader siteReader,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _secureIds = secureIds;
        _scope = scope;
        _siteReader = siteReader;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the <see cref="GetVenueProfilesQuery"/> request.
    /// </summary>
    public async Task<Result<PagedResult<VenueProfileListResponse>>> Handle(
        GetVenueProfilesQuery request,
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
        var allowedSiteIds = await _scope.GetAccessibleSiteIdsAsync(tenantId, targets, ct);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _repository.GetPagedAsync(
            page,
            pageSize,
            request.Search,
            allowedSiteIds,
            ct
        );

        var dtos = items.Select(x => x.ToListResponse(_secureIds)).ToList();

        var distinctSitePairs = items
            .Select(v => (TenantId: v.TenantId ?? tenantId, SiteId: v.SiteId))
            .Where(x => x.TenantId != Guid.Empty && x.SiteId != Guid.Empty)
            .Distinct()
            .ToList();

        var distinctSiteIds = distinctSitePairs.Select(x => x.SiteId).ToList();
        var siteResults = await _siteReader.GetByIdsAsync(tenantId, distinctSiteIds, ct);

        var siteNames = siteResults
            .Where(x => x.IsSuccess)
            .ToDictionary(r => r.Value.SiteId, r => r.Value.Name);

        var enrichedDtos = dtos.Select(
                (dto, index) =>
                {
                    var entity = items[index];
                    return siteNames.TryGetValue(entity.SiteId, out var sName)
                        ? dto with
                        {
                            SiteName = sName,
                        }
                        : dto;
                }
            )
            .ToList();

        return new PagedResult<VenueProfileListResponse>(enrichedDtos, totalCount, page, pageSize);
    }
}

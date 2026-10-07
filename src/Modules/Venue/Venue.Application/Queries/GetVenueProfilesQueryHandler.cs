using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Venue.Application.DTOs;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for GetVenueProfilesQuery
/// </summary>
public sealed class GetVenueProfilesQueryHandler
    : IRequestHandler<GetVenueProfilesQuery, Result<PagedResult<VenueProfileListResponse>>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IMapper _mapper;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ISiteReader _siteReader;
    private readonly ICurrentUser _currentUser;

    public GetVenueProfilesQueryHandler(
        IVenueProfileRepository repository,
        IMapper mapper,
        IOperationalScopeAccessResolver scope,
        ISiteReader siteReader,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _mapper = mapper;
        _scope = scope;
        _siteReader = siteReader;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<VenueProfileListResponse>>> Handle(
        GetVenueProfilesQuery request,
        CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId ?? Guid.Empty;
        if (tenantId == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "A tenant context is required.");
        }

        var targetTuples = await _repository.GetAllTargetsAsync(tenantId, ct);
        var targets = targetTuples.Select(t => new OperationalScopeTarget(t.SiteId, t.FacilityId, t.ResourceId)).ToList();
        var allowedSiteIds = await _scope.GetAccessibleSiteIdsAsync(tenantId, targets, ct);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _repository.GetPagedAsync(
            page,
            pageSize,
            request.Search,
            allowedSiteIds,
            ct);

        var dtos = _mapper.Map<List<VenueProfileListResponse>>(items);

        var distinctSitePairs = items
            .Select(v => (TenantId: v.TenantId ?? tenantId, v.SiteId))
            .Where(x => x.TenantId != Guid.Empty && x.SiteId != Guid.Empty)
            .Distinct()
            .ToList();

        var sitePairs = await Task.WhenAll(distinctSitePairs.Select(async pair => 
        {
            var res = await _siteReader.GetByIdAsync(pair.TenantId, pair.SiteId, ct);
            return (pair.SiteId, Name: res.Value?.Name);
        }));

        var siteNames = sitePairs
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .GroupBy(x => x.SiteId)
            .ToDictionary(g => g.Key, g => g.First().Name!);

        var enrichedDtos = dtos.Select((dto, index) =>
        {
            var entity = items[index];
            return siteNames.TryGetValue(entity.SiteId, out var sName)
                ? dto with { SiteName = sName }
                : dto;
        }).ToList();

        return new PagedResult<VenueProfileListResponse>(
            enrichedDtos,
            totalCount,
            page,
            pageSize);
    }
}

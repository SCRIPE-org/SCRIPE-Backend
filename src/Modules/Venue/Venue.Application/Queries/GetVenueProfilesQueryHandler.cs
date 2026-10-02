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
    private readonly FacilityOperationalScopeGuard _scopeGuard;
    private readonly ISiteReader _siteReader;
    private readonly ICurrentUser _currentUser;

    public GetVenueProfilesQueryHandler(
        IVenueProfileRepository repository,
        IMapper mapper,
        FacilityOperationalScopeGuard scopeGuard,
        ISiteReader siteReader,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _mapper = mapper;
        _scopeGuard = scopeGuard;
        _siteReader = siteReader;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<VenueProfileListResponse>>> Handle(
        GetVenueProfilesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var authorized = new List<Venue.Domain.Entities.VenueProfile>();
        foreach (var item in items)
        {
            if ((await _scopeGuard.EnsureCanAccessAsync(item, ct)).IsSuccess)
                authorized.Add(item);
        }

        var visible = authorized.Count == items.Count ? items : authorized;
        var dtos = _mapper.Map<List<VenueProfileListResponse>>(visible);

        var distinctSitePairs = visible
            .Select(v => (TenantId: v.TenantId ?? _currentUser.TenantId ?? Guid.Empty, v.SiteId))
            .Where(x => x.TenantId != Guid.Empty && x.SiteId != Guid.Empty)
            .Distinct()
            .ToList();

        var siteNames = new Dictionary<Guid, string>();
        foreach (var (tenantId, siteId) in distinctSitePairs)
        {
            var siteResult = await _siteReader.GetByIdAsync(tenantId, siteId, ct);
            if (siteResult.IsSuccess && !string.IsNullOrWhiteSpace(siteResult.Value.Name))
            {
                siteNames[siteId] = siteResult.Value.Name;
            }
        }

        var enrichedDtos = dtos.Select((dto, idx) =>
        {
            var entity = visible[idx];
            return siteNames.TryGetValue(entity.SiteId, out var sName)
                ? dto with { SiteName = sName }
                : dto;
        }).ToList();

        return new PagedResult<VenueProfileListResponse>(
            enrichedDtos,
            authorized.Count == items.Count ? totalCount : authorized.Count,
            request.Page,
            request.PageSize);
    }
}

using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Authorization;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>
/// Handler for GetSchedulableResourcesQuery
/// </summary>
public sealed class GetSchedulableResourcesQueryHandler
    : IRequestHandler<GetSchedulableResourcesQuery, Result<PagedResult<SchedulableResourceListResponse>>>
{
    public const int MaxFacilityResourceProfileFilters = 100;

    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _ids;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;

    public GetSchedulableResourcesQueryHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService ids,
        IMapper mapper,
        ILocalizer localizer,
        VenueOperationalScopeGuard scope)
    {
        _repository = repository;
        _ids = ids;
        _mapper = mapper;
        _l = localizer;
        _scope = scope;
    }

    public async Task<Result<PagedResult<SchedulableResourceListResponse>>> Handle(
        GetSchedulableResourcesQuery request,
        CancellationToken ct)
    {
        var publicProfileIds = request.FacilityResourceProfileIds?
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray() ?? [];

        if (publicProfileIds.Length > MaxFacilityResourceProfileFilters)
        {
            return Error.Validation(ErrorCodes.Range, _l["schedulableResource.profileFilterBounds"]);
        }

        var profileIds = new List<Guid>(publicProfileIds.Length);
        foreach (var publicId in publicProfileIds)
        {
            var profileId = _ids.TryDecrypt(publicId);
            if (!profileId.HasValue || profileId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, _l["schedulableResource.profileFilterInvalid"]);
            }

            profileIds.Add(profileId.Value);
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            profileIds,
            ct);

        var authorized = new List<ResourceSchedulingBooking.Domain.Entities.SchedulableResource>();
        foreach (var item in items)
        {
            if ((await _scope.EnsureCanAccessAsync(item, ct)).IsSuccess)
                authorized.Add(item);
        }

        var dtos = _mapper.Map<List<SchedulableResourceListResponse>>(
            authorized.Count == items.Count ? items : authorized);
        return new PagedResult<SchedulableResourceListResponse>(
            dtos,
            // The repository count is deliberately not exposed in Restricted mode until the
            // hierarchy reader has a bulk scope projection. It must never disclose how many
            // resources exist outside the caller's grant.
            authorized.Count == items.Count ? totalCount : authorized.Count,
            request.Page,
            request.PageSize);
    }
}

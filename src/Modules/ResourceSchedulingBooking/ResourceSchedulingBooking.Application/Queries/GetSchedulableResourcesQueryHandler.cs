using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using ResourceSchedulingBooking.Application.DTOs;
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

    public GetSchedulableResourcesQueryHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService ids,
        IMapper mapper,
        ILocalizer localizer)
    {
        _repository = repository;
        _ids = ids;
        _mapper = mapper;
        _l = localizer;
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

        var dtos = _mapper.Map<List<SchedulableResourceListResponse>>(items);
        return new PagedResult<SchedulableResourceListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

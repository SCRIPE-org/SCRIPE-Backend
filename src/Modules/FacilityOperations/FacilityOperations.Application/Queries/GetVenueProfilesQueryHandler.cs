using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Handler for GetVenueProfilesQuery
/// </summary>
public sealed class GetVenueProfilesQueryHandler
    : IRequestHandler<GetVenueProfilesQuery, Result<PagedResult<VenueProfileListResponse>>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IMapper _mapper;

    public GetVenueProfilesQueryHandler(
        IVenueProfileRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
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

        var dtos = _mapper.Map<List<VenueProfileListResponse>>(items);
        return new PagedResult<VenueProfileListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

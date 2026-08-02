using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Handler for GetFacilityResourceProfilesQuery
/// </summary>
public sealed class GetFacilityResourceProfilesQueryHandler
    : IRequestHandler<GetFacilityResourceProfilesQuery, Result<PagedResult<FacilityResourceProfileListResponse>>>
{
    private readonly IFacilityResourceProfileRepository _repository;
    private readonly IMapper _mapper;

    public GetFacilityResourceProfilesQueryHandler(
        IFacilityResourceProfileRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<FacilityResourceProfileListResponse>>> Handle(
        GetFacilityResourceProfilesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<FacilityResourceProfileListResponse>>(items);
        return new PagedResult<FacilityResourceProfileListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Handler for GetFacilitiesQuery
/// </summary>
public sealed class GetFacilitiesQueryHandler
    : IRequestHandler<GetFacilitiesQuery, Result<PagedResult<FacilityListResponse>>>
{
    private readonly IFacilityRepository _repository;
    private readonly IMapper _mapper;

    public GetFacilitiesQueryHandler(
        IFacilityRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<FacilityListResponse>>> Handle(
        GetFacilitiesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<FacilityListResponse>>(items);
        return new PagedResult<FacilityListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

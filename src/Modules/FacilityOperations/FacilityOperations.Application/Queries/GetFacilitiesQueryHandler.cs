using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Application.Authorization;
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
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    public GetFacilitiesQueryHandler(
        IFacilityRepository repository,
        IMapper mapper,
        FacilityOperationalScopeGuard scopeGuard)
    {
        _repository = repository;
        _mapper = mapper;
        _scopeGuard = scopeGuard;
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

        var authorized = new List<FacilityOperations.Domain.Entities.Facility>();
        foreach (var item in items)
        {
            if ((await _scopeGuard.EnsureCanAccessAsync(item, ct)).IsSuccess)
                authorized.Add(item);
        }

        var visible = authorized.Count == items.Count ? items : authorized;
        var dtos = _mapper.Map<List<FacilityListResponse>>(visible);
        return new PagedResult<FacilityListResponse>(
            dtos,
            authorized.Count == items.Count ? totalCount : authorized.Count,
            request.Page,
            request.PageSize);
    }
}

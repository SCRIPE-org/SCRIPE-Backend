using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Venue.Application.DTOs;
using Venue.Application.Authorization;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for GetFacilitiesQuery
/// </summary>
public sealed class GetFacilitiesQueryHandler
    : IRequestHandler<GetFacilitiesQuery, Result<PagedResult<FacilityListResponse>>>
{
    private readonly IFacilityRepository _repository;
    private readonly IMapper _mapper;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ICurrentUser _currentUser;

    public GetFacilitiesQueryHandler(
        IFacilityRepository repository,
        IMapper mapper,
        IOperationalScopeAccessResolver scope,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _mapper = mapper;
        _scope = scope;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<FacilityListResponse>>> Handle(
        GetFacilitiesQuery request,
        CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId ?? Guid.Empty;
        if (tenantId == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "A tenant context is required.");
        }

        var targetTuples = await _repository.GetAllTargetsAsync(tenantId, ct);
        var targets = targetTuples.Select(t => new OperationalScopeTarget(t.SiteId, t.FacilityId, t.ResourceId)).ToList();
        var allowedFacilityIds = await _scope.GetAccessibleFacilityIdsAsync(tenantId, targets, ct);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _repository.GetPagedAsync(
            page,
            pageSize,
            request.Search,
            allowedFacilityIds,
            ct);

        var dtos = _mapper.Map<List<FacilityListResponse>>(items);
        return new PagedResult<FacilityListResponse>(
            dtos,
            totalCount,
            page,
            pageSize);
    }
}

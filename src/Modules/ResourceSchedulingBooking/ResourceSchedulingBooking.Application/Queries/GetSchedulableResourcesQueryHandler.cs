using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>
/// Handler for GetSchedulableResourcesQuery
/// </summary>
public sealed class GetSchedulableResourcesQueryHandler
    : IRequestHandler<GetSchedulableResourcesQuery, Result<PagedResult<SchedulableResourceListResponse>>>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IMapper _mapper;

    public GetSchedulableResourcesQueryHandler(
        ISchedulableResourceRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<SchedulableResourceListResponse>>> Handle(
        GetSchedulableResourcesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<SchedulableResourceListResponse>>(items);
        return new PagedResult<SchedulableResourceListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

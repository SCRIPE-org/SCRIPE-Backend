using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using WorkManagement.Application.DTOs;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Queries;

/// <summary>
/// Handler for GetWorkItemsQuery
/// </summary>
public sealed class GetWorkItemsQueryHandler
    : IRequestHandler<GetWorkItemsQuery, Result<PagedResult<WorkItemListResponse>>>
{
    private readonly IWorkItemRepository _repository;
    private readonly IMapper _mapper;

    public GetWorkItemsQueryHandler(IWorkItemRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<WorkItemListResponse>>> Handle(
        GetWorkItemsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.OwnerEntityTypeKey,
            ct
        );

        var dtos = _mapper.Map<List<WorkItemListResponse>>(items);
        return new PagedResult<WorkItemListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

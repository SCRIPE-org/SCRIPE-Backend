using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using WorkManagement.Application.DTOs;
using WorkManagement.Application.Mapping;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Queries;

/// <summary>
/// Handler for GetWorkItemsQuery
/// </summary>
public sealed class GetWorkItemsQueryHandler
    : IRequestHandler<GetWorkItemsQuery, Result<PagedResult<WorkItemListResponse>>>
{
    private readonly IWorkItemRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetWorkItemsQueryHandler(IWorkItemRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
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

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<WorkItemListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

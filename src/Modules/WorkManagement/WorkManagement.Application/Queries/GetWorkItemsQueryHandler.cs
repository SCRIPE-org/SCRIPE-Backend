using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly ICurrentUser _currentUser;

    public GetWorkItemsQueryHandler(
        IWorkItemRepository repository,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<WorkItemListResponse>>> Handle(
        GetWorkItemsQuery request,
        CancellationToken ct
    )
    {
        if (!WorkItemAccessGuard.HasTenantListAccess(_currentUser))
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var scopedActorId = WorkItemAccessGuard.ResolveOwnActorFilter(
            _currentUser,
            "work-items.view"
        );

        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _repository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.OwnerEntityTypeKey,
                    ct,
                    scopedActorId
                )
                : await _repository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.OwnerEntityTypeKey,
                    ct,
                    scopedActorId,
                    request.SortBy,
                    request.SortDirection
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

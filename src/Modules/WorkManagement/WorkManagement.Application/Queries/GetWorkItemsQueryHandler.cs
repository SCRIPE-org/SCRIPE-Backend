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
    private readonly IEntityReadAuthorizer? _ownerAuthorizer;

    public GetWorkItemsQueryHandler(
        IWorkItemRepository repository,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IEntityReadAuthorizer? ownerAuthorizer = null
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
        _ownerAuthorizer = ownerAuthorizer;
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

        var ownerDecisions = new Dictionary<(string Key, Guid Id), bool>();
        var permitted = new List<WorkManagement.Domain.Entities.WorkItem>(items.Count);
        foreach (var item in items)
        {
            var hasType = !string.IsNullOrWhiteSpace(item.OwnerEntityTypeKey);
            var hasId = item.OwnerEntityId is { } oid && oid != Guid.Empty;
            if (!hasType && !hasId)
            {
                permitted.Add(item);
                continue;
            }

            if (!hasType || !hasId || _ownerAuthorizer is null)
                continue;

            var cacheKey = (
                item.OwnerEntityTypeKey!.Trim().ToLowerInvariant(),
                item.OwnerEntityId!.Value
            );
            if (!ownerDecisions.TryGetValue(cacheKey, out var canRead))
            {
                canRead = await WorkItemAccessGuard.CanAccessOwnerAsync(_ownerAuthorizer, item, ct);
                ownerDecisions[cacheKey] = canRead;
            }

            if (canRead)
            {
                permitted.Add(item);
            }
        }

        var adjustedTotal = Math.Max(permitted.Count, totalCount - (items.Count - permitted.Count));
        var dtos = permitted.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<WorkItemListResponse>(
            dtos,
            adjustedTotal,
            request.Page,
            request.PageSize
        );
    }
}

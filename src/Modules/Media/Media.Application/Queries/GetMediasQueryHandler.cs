using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Media.Application.DTOs;
using Media.Application.Mapping;
using Media.Application.Services;
using Media.Domain.Interfaces;

namespace Media.Application.Queries;

/// <summary>
/// Handler for GetMediasQuery
/// </summary>
public sealed class GetMediasQueryHandler
    : IRequestHandler<GetMediasQuery, Result<PagedResult<MediasListResponse>>>
{
    private readonly IMediasRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;

    public GetMediasQueryHandler(
        IMediasRepository repository,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<MediasListResponse>>> Handle(
        GetMediasQuery request,
        CancellationToken ct
    )
    {
        if (!MediasAccessGuard.HasTenantListAccess(_currentUser))
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var scopedItems = items
            .Where(item => MediasAccessGuard.CanAccessTenant(_currentUser, item.TenantId))
            .ToList();
        var adjustedTotal = Math.Max(
            scopedItems.Count,
            totalCount - (items.Count - scopedItems.Count)
        );
        var dtos = scopedItems.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<MediasListResponse>(
            dtos,
            adjustedTotal,
            request.Page,
            request.PageSize
        );
    }
}

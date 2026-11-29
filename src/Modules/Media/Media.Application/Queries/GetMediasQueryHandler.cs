using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Media.Application.DTOs;
using Media.Application.Mapping;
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

    public GetMediasQueryHandler(IMediasRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<MediasListResponse>>> Handle(
        GetMediasQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<MediasListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

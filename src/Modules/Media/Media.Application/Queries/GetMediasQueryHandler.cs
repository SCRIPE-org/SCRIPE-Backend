using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Media.Application.DTOs;
using Media.Domain.Interfaces;

namespace Media.Application.Queries;

/// <summary>
/// Handler for GetMediasQuery
/// </summary>
public sealed class GetMediasQueryHandler
    : IRequestHandler<GetMediasQuery, Result<PagedResult<MediasListResponse>>>
{
    private readonly IMediasRepository _repository;
    private readonly IMapper _mapper;

    public GetMediasQueryHandler(IMediasRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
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

        var dtos = _mapper.Map<List<MediasListResponse>>(items);
        return new PagedResult<MediasListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

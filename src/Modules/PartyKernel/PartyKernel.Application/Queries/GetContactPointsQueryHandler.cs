using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetContactPointsQuery
/// </summary>
public sealed class GetContactPointsQueryHandler
    : IRequestHandler<GetContactPointsQuery, Result<PagedResult<ContactPointListResponse>>>
{
    private readonly IContactPointRepository _repository;
    private readonly IMapper _mapper;

    public GetContactPointsQueryHandler(
        IContactPointRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<ContactPointListResponse>>> Handle(
        GetContactPointsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<ContactPointListResponse>>(items);
        return new PagedResult<ContactPointListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartiesQuery
/// </summary>
public sealed class GetPartiesQueryHandler
    : IRequestHandler<GetPartiesQuery, Result<PagedResult<PartyListResponse>>>
{
    private readonly IPartyRepository _repository;
    private readonly IMapper _mapper;

    public GetPartiesQueryHandler(
        IPartyRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PartyListResponse>>> Handle(
        GetPartiesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<PartyListResponse>>(items);
        return new PagedResult<PartyListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

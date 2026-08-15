using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyPeopleQuery
/// </summary>
public sealed class GetPartyPeopleQueryHandler
    : IRequestHandler<GetPartyPeopleQuery, Result<PagedResult<PartyPersonListResponse>>>
{
    private readonly IPartyPersonRepository _repository;
    private readonly IMapper _mapper;

    public GetPartyPeopleQueryHandler(
        IPartyPersonRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PartyPersonListResponse>>> Handle(
        GetPartyPeopleQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<PartyPersonListResponse>>(items);
        return new PagedResult<PartyPersonListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

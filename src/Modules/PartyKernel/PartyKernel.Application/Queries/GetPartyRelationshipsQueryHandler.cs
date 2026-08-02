using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyRelationshipsQuery
/// </summary>
public sealed class GetPartyRelationshipsQueryHandler
    : IRequestHandler<GetPartyRelationshipsQuery, Result<PagedResult<PartyRelationshipListResponse>>>
{
    private readonly IPartyRelationshipRepository _repository;
    private readonly IMapper _mapper;

    public GetPartyRelationshipsQueryHandler(
        IPartyRelationshipRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PartyRelationshipListResponse>>> Handle(
        GetPartyRelationshipsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<PartyRelationshipListResponse>>(items);
        return new PagedResult<PartyRelationshipListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

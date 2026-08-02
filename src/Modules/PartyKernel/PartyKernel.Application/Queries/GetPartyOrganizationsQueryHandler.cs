using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyOrganizationsQuery
/// </summary>
public sealed class GetPartyOrganizationsQueryHandler
    : IRequestHandler<GetPartyOrganizationsQuery, Result<PagedResult<PartyOrganizationListResponse>>>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IMapper _mapper;

    public GetPartyOrganizationsQueryHandler(
        IPartyOrganizationRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PartyOrganizationListResponse>>> Handle(
        GetPartyOrganizationsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<PartyOrganizationListResponse>>(items);
        return new PagedResult<PartyOrganizationListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyRolesQuery
/// </summary>
public sealed class GetPartyRolesQueryHandler
    : IRequestHandler<GetPartyRolesQuery, Result<PagedResult<PartyRoleListResponse>>>
{
    private readonly IPartyRoleRepository _repository;
    private readonly IMapper _mapper;

    public GetPartyRolesQueryHandler(
        IPartyRoleRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PartyRoleListResponse>>> Handle(
        GetPartyRolesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = request.PartyId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.PartyId,
                ct)
            : await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                ct);

        var dtos = _mapper.Map<List<PartyRoleListResponse>>(items);
        return new PagedResult<PartyRoleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyRolesQuery
/// </summary>
public sealed class GetPartyRolesQueryHandler
    : IRequestHandler<GetPartyRolesQuery, Result<PagedResult<PartyRoleListResponse>>>
{
    private readonly IPartyRoleRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetPartyRolesQueryHandler(IPartyRoleRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<PartyRoleListResponse>>> Handle(
        GetPartyRolesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = request.PartyId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.PartyId,
                ct
            )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<PartyRoleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

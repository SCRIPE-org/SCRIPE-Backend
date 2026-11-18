using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetTeamsQuery
/// </summary>
public sealed class GetTeamsQueryHandler
    : IRequestHandler<GetTeamsQuery, Result<PagedResult<TeamListResponse>>>
{
    private readonly ITeamRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetTeamsQueryHandler(ITeamRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<TeamListResponse>>> Handle(
        GetTeamsQuery request,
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
        return new PagedResult<TeamListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

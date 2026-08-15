using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
    private readonly IMapper _mapper;

    public GetTeamsQueryHandler(
        ITeamRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<TeamListResponse>>> Handle(
        GetTeamsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<TeamListResponse>>(items);
        return new PagedResult<TeamListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetSitesQuery
/// </summary>
public sealed class GetSitesQueryHandler
    : IRequestHandler<GetSitesQuery, Result<PagedResult<SiteListResponse>>>
{
    private readonly ISiteRepository _repository;
    private readonly IMapper _mapper;

    public GetSitesQueryHandler(
        ISiteRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<SiteListResponse>>> Handle(
        GetSitesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct);

        var dtos = _mapper.Map<List<SiteListResponse>>(items);
        return new PagedResult<SiteListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

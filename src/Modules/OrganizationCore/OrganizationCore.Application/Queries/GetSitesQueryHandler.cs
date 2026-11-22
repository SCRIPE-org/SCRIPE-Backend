using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetSitesQuery
/// </summary>
public sealed class GetSitesQueryHandler
    : IRequestHandler<GetSitesQuery, Result<PagedResult<SiteListResponse>>>
{
    private readonly ISiteRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetSitesQueryHandler(ISiteRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<SiteListResponse>>> Handle(
        GetSitesQuery request,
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
        return new PagedResult<SiteListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetBusinessUnitsQuery
/// </summary>
public sealed class GetBusinessUnitsQueryHandler
    : IRequestHandler<GetBusinessUnitsQuery, Result<PagedResult<BusinessUnitListResponse>>>
{
    private readonly IBusinessUnitRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetBusinessUnitsQueryHandler(IBusinessUnitRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<BusinessUnitListResponse>>> Handle(
        GetBusinessUnitsQuery request,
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
        return new PagedResult<BusinessUnitListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetBusinessUnitsQuery
/// </summary>
public sealed class GetBusinessUnitsQueryHandler
    : IRequestHandler<GetBusinessUnitsQuery, Result<PagedResult<BusinessUnitListResponse>>>
{
    private readonly IBusinessUnitRepository _repository;
    private readonly IMapper _mapper;

    public GetBusinessUnitsQueryHandler(IBusinessUnitRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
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

        var dtos = _mapper.Map<List<BusinessUnitListResponse>>(items);
        return new PagedResult<BusinessUnitListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

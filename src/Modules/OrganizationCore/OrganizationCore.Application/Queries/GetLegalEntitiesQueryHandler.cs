using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetLegalEntitiesQuery
/// </summary>
public sealed class GetLegalEntitiesQueryHandler
    : IRequestHandler<GetLegalEntitiesQuery, Result<PagedResult<LegalEntityListResponse>>>
{
    private readonly ILegalEntityRepository _repository;
    private readonly IMapper _mapper;

    public GetLegalEntitiesQueryHandler(ILegalEntityRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<LegalEntityListResponse>>> Handle(
        GetLegalEntitiesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var dtos = _mapper.Map<List<LegalEntityListResponse>>(items);
        return new PagedResult<LegalEntityListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

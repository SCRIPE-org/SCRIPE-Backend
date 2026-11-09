using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Queries;

/// <summary>
/// Handler for GetIntegrationsQuery
/// </summary>
public sealed class GetIntegrationsQueryHandler
    : IRequestHandler<GetIntegrationsQuery, Result<PagedResult<IntegrationListResponse>>>
{
    private readonly IIntegrationRepository _repository;
    private readonly IMapper _mapper;

    public GetIntegrationsQueryHandler(IIntegrationRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<IntegrationListResponse>>> Handle(
        GetIntegrationsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var dtos = _mapper.Map<List<IntegrationListResponse>>(items);
        return new PagedResult<IntegrationListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

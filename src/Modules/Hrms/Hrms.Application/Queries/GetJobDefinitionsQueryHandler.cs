using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetJobDefinitionsQueryHandler
    : IRequestHandler<GetJobDefinitionsQuery, Result<PagedResult<JobDefinitionListResponse>>>
{
    private readonly IJobDefinitionRepository _repository;
    private readonly IMapper _mapper;

    public GetJobDefinitionsQueryHandler(
        IJobDefinitionRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<JobDefinitionListResponse>>> Handle(
        GetJobDefinitionsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            ct);

        var dtos = _mapper.Map<List<JobDefinitionListResponse>>(items);
        return new PagedResult<JobDefinitionListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

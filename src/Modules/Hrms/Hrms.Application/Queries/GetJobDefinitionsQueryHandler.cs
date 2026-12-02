using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetJobDefinitionsQueryHandler
    : IRequestHandler<GetJobDefinitionsQuery, Result<PagedResult<JobDefinitionListResponse>>>
{
    private readonly IJobDefinitionRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetJobDefinitionsQueryHandler(
        IJobDefinitionRepository repository,
        SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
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

        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();
        return new PagedResult<JobDefinitionListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetJobGradesQueryHandler
    : IRequestHandler<GetJobGradesQuery, Result<PagedResult<JobGradeListResponse>>>
{
    private readonly IJobGradeRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetJobGradesQueryHandler(
        IJobGradeRepository repository,
        SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<JobGradeListResponse>>> Handle(
        GetJobGradesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            ct);

        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();
        return new PagedResult<JobGradeListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

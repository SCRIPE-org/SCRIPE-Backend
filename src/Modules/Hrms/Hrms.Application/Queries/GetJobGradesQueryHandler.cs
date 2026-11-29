using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetJobGradesQueryHandler
    : IRequestHandler<GetJobGradesQuery, Result<PagedResult<JobGradeListResponse>>>
{
    private readonly IJobGradeRepository _repository;
    private readonly IMapper _mapper;

    public GetJobGradesQueryHandler(
        IJobGradeRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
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

        var dtos = _mapper.Map<List<JobGradeListResponse>>(items);
        return new PagedResult<JobGradeListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

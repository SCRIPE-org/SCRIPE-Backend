using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetWorkSchedulesQueryHandler
    : IRequestHandler<GetWorkSchedulesQuery, Result<PagedResult<WorkScheduleListResponse>>>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly IMapper _mapper;

    public GetWorkSchedulesQueryHandler(
        IWorkScheduleRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<WorkScheduleListResponse>>> Handle(
        GetWorkSchedulesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            ct);

        var dtos = _mapper.Map<List<WorkScheduleListResponse>>(items);
        return new PagedResult<WorkScheduleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

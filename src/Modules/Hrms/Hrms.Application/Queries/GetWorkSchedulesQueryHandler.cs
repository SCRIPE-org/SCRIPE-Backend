using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetWorkSchedulesQueryHandler
    : IRequestHandler<GetWorkSchedulesQuery, Result<PagedResult<WorkScheduleListResponse>>>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetWorkSchedulesQueryHandler(
        IWorkScheduleRepository repository,
        SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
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

        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();
        return new PagedResult<WorkScheduleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}

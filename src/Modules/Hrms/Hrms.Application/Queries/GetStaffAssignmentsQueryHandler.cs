using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffAssignmentsQuery
/// </summary>
public sealed class GetStaffAssignmentsQueryHandler
    : IRequestHandler<GetStaffAssignmentsQuery, Result<PagedResult<StaffAssignmentListResponse>>>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IMapper _mapper;

    public GetStaffAssignmentsQueryHandler(IStaffAssignmentRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<StaffAssignmentListResponse>>> Handle(
        GetStaffAssignmentsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.SortBy,
            request.SortDirection,
            ct
        );

        var dtos = _mapper.Map<List<StaffAssignmentListResponse>>(items);
        return new PagedResult<StaffAssignmentListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

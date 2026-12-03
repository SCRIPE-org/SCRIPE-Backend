using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffAssignmentsQuery
/// </summary>
public sealed class GetStaffAssignmentsQueryHandler
    : IRequestHandler<GetStaffAssignmentsQuery, Result<PagedResult<StaffAssignmentListResponse>>>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetStaffAssignmentsQueryHandler(
        IStaffAssignmentRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<StaffAssignmentListResponse>>> Handle(
        GetStaffAssignmentsQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("staff-assignments", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("AssignmentType", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<StaffAssignmentListResponse>(
                Array.Empty<StaffAssignmentListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var effectiveSortBy = request.SortBy;
        var effectiveSortDirection = request.SortDirection;
        if (
            !string.IsNullOrWhiteSpace(request.SortBy)
            && restricted is not null
            && restricted.Contains(request.SortBy.Trim(), StringComparer.OrdinalIgnoreCase)
        )
        {
            effectiveSortBy = null;
            effectiveSortDirection = null;
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            effectiveSortBy,
            effectiveSortDirection,
            ct
        );

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<StaffAssignmentListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

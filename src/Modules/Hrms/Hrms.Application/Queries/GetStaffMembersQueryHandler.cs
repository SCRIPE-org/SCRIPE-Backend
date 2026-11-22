using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffMembersQuery
/// </summary>
public sealed class GetStaffMembersQueryHandler
    : IRequestHandler<GetStaffMembersQuery, Result<PagedResult<StaffMemberListResponse>>>
{
    private readonly IStaffMemberRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetStaffMembersQueryHandler(IStaffMemberRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<StaffMemberListResponse>>> Handle(
        GetStaffMembersQuery request,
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

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<StaffMemberListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffMembersQuery
/// </summary>
public sealed class GetStaffMembersQueryHandler
    : IRequestHandler<GetStaffMembersQuery, Result<PagedResult<StaffMemberListResponse>>>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IMapper _mapper;

    public GetStaffMembersQueryHandler(IStaffMemberRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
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

        var dtos = _mapper.Map<List<StaffMemberListResponse>>(items);
        return new PagedResult<StaffMemberListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffAvailabilitiesQuery
/// </summary>
public sealed class GetStaffAvailabilitiesQueryHandler
    : IRequestHandler<
        GetStaffAvailabilitiesQuery,
        Result<PagedResult<StaffAvailabilityListResponse>>
    >
{
    private readonly IStaffAvailabilityRepository _repository;
    private readonly IMapper _mapper;

    public GetStaffAvailabilitiesQueryHandler(
        IStaffAvailabilityRepository repository,
        IMapper mapper
    )
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<StaffAvailabilityListResponse>>> Handle(
        GetStaffAvailabilitiesQuery request,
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

        var dtos = _mapper.Map<List<StaffAvailabilityListResponse>>(items);
        return new PagedResult<StaffAvailabilityListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffCompetenciesQuery
/// </summary>
public sealed class GetStaffCompetenciesQueryHandler
    : IRequestHandler<GetStaffCompetenciesQuery, Result<PagedResult<StaffCompetencyListResponse>>>
{
    private readonly IStaffCompetencyRepository _repository;
    private readonly IMapper _mapper;

    public GetStaffCompetenciesQueryHandler(IStaffCompetencyRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<StaffCompetencyListResponse>>> Handle(
        GetStaffCompetenciesQuery request,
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

        var dtos = _mapper.Map<List<StaffCompetencyListResponse>>(items);
        return new PagedResult<StaffCompetencyListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

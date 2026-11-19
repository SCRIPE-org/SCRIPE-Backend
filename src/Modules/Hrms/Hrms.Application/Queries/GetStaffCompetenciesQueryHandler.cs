using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffCompetenciesQuery
/// </summary>
public sealed class GetStaffCompetenciesQueryHandler
    : IRequestHandler<GetStaffCompetenciesQuery, Result<PagedResult<StaffCompetencyListResponse>>>
{
    private readonly IStaffCompetencyRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetStaffCompetenciesQueryHandler(
        IStaffCompetencyRepository repository,
        SecureIdMapper ids
    )
    {
        _repository = repository;
        _ids = ids;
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

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<StaffCompetencyListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

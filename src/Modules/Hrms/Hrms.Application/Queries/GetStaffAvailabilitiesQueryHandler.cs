using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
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
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetStaffAvailabilitiesQueryHandler(
        IStaffAvailabilityRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<StaffAvailabilityListResponse>>> Handle(
        GetStaffAvailabilitiesQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("staff-availabilities", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("StaffMemberId", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<StaffAvailabilityListResponse>(
                Array.Empty<StaffAvailabilityListResponse>(),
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
        return new PagedResult<StaffAvailabilityListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

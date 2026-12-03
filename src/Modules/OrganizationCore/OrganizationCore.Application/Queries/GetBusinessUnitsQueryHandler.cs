using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetBusinessUnitsQuery
/// </summary>
public sealed class GetBusinessUnitsQueryHandler
    : IRequestHandler<GetBusinessUnitsQuery, Result<PagedResult<BusinessUnitListResponse>>>
{
    private readonly IBusinessUnitRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetBusinessUnitsQueryHandler(
        IBusinessUnitRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<BusinessUnitListResponse>>> Handle(
        GetBusinessUnitsQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("business-units", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("Name", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<BusinessUnitListResponse>(
                Array.Empty<BusinessUnitListResponse>(),
                0,
                request.Page,
                request.PageSize
            );
        }

        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            request.SortBy,
            restricted
        );
        var effectiveSortDirection =
            effectiveSortBy is null && !string.IsNullOrWhiteSpace(request.SortBy)
                ? null
                : request.SortDirection;

        var (items, totalCount) =
            !string.IsNullOrWhiteSpace(effectiveSortBy)
            || !string.IsNullOrWhiteSpace(effectiveSortDirection)
                ? await _repository.GetPagedSortedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
                : await _repository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    ct
                );

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<BusinessUnitListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

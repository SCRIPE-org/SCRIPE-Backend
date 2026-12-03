using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetLegalEntitiesQuery
/// </summary>
public sealed class GetLegalEntitiesQueryHandler
    : IRequestHandler<GetLegalEntitiesQuery, Result<PagedResult<LegalEntityListResponse>>>
{
    private readonly ILegalEntityRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetLegalEntitiesQueryHandler(
        ILegalEntityRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<LegalEntityListResponse>>> Handle(
        GetLegalEntitiesQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("legal-entities", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("Name", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<LegalEntityListResponse>(
                Array.Empty<LegalEntityListResponse>(),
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
        return new PagedResult<LegalEntityListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

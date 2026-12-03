using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetShiftTemplatesQueryHandler
    : IRequestHandler<GetShiftTemplatesQuery, Result<PagedResult<ShiftTemplateListResponse>>>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetShiftTemplatesQueryHandler(
        IShiftTemplateRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<ShiftTemplateListResponse>>> Handle(
        GetShiftTemplatesQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("shift-templates", ct)
            : null;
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
                    request.IsActive,
                    effectiveSortBy,
                    effectiveSortDirection,
                    ct
                )
                : await _repository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.IsActive,
                    ct
                );

        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();
        return new PagedResult<ShiftTemplateListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

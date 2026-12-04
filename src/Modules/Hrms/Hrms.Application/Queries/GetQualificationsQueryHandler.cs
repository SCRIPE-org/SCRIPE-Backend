using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetQualificationsQuery
/// </summary>
public sealed class GetQualificationsQueryHandler
    : IRequestHandler<GetQualificationsQuery, Result<PagedResult<QualificationListResponse>>>
{
    private readonly IQualificationRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetQualificationsQueryHandler(
        IQualificationRepository repository,
        SecureIdMapper ids,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<QualificationListResponse>>> Handle(
        GetQualificationsQuery request,
        CancellationToken ct
    )
    {
        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("qualifications", ct)
            : null;

        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && restricted is not null
            && restricted.Contains("Title", StringComparer.OrdinalIgnoreCase)
        )
        {
            return new PagedResult<QualificationListResponse>(
                Array.Empty<QualificationListResponse>(),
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
        return new PagedResult<QualificationListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

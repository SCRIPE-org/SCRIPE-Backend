using AstraFlow.Mapper;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Application.Projections;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for GetFeaturesQuery.
/// Uses AstraFlow FeatureListProjection to push SELECT to the database.
/// </summary>
public sealed class GetFeaturesQueryHandler
    : IRequestHandler<GetFeaturesQuery, Result<PagedResult<FeatureListResponse>>>
{
    private readonly IFeatureRepository _repository;
    private readonly FeatureListProjection _projection;

    public GetFeaturesQueryHandler(IFeatureRepository repository, FeatureListProjection projection)
    {
        _repository = repository;
        _projection = projection;
    }

    public async Task<Result<PagedResult<FeatureListResponse>>> Handle(
        GetFeaturesQuery request,
        CancellationToken ct
    )
    {
        var query = _repository.AsNoTracking().Where(f => !f.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.ToLower();
            query = query.Where(f =>
                f.Name.ToLower().Contains(s)
                || f.DisplayNameEn.ToLower().Contains(s)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(f => f.SortOrder)
            .ThenBy(f => f.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ProjectWith(_projection)
            .ToListAsync(ct);

        return new PagedResult<FeatureListResponse>(
            items,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

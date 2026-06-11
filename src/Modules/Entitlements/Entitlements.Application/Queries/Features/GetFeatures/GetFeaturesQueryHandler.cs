using Entitlements.Application.Queries.Features.GetFeatures;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Application.Projections;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Queries.Features.GetFeatures;

/// <summary>
/// Handler for GetFeaturesQuery.
/// Uses AstraFlow FeatureListProjection to push SELECT to the database.
/// </summary>
public sealed class GetFeaturesQueryHandler
    : IRequestHandler<GetFeaturesQuery, Result<PagedResult<FeatureListResponse>>>
{
    private readonly IFeatureRepository _repository;
    private readonly FeatureListProjection _projection;
    private readonly IIdEncryptionService _idEncryption;

    public GetFeaturesQueryHandler(
        IFeatureRepository repository,
        FeatureListProjection projection,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _projection = projection;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<FeatureListResponse>>> Handle(
        GetFeaturesQuery request,
        CancellationToken ct
    )
    {
        var query = _repository.AsNoTracking().Where(f => !f.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = $"%{request.Search}%";
            query = query.Where(f =>
                EF.Functions.Like(f.Name, s)
                || EF.Functions.Like(f.DisplayNameEn, s)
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

        // Encrypt IDs post-materialization (projections select raw GUIDs from database)
        var encryptedItems = items.Select(f => f with
        {
            Id = _idEncryption.Encrypt(Guid.Parse(f.Id))
        }).ToList();

        return new PagedResult<FeatureListResponse>(
            encryptedItems,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

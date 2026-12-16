using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Projections;
using Entitlements.Application.Queries.Features.GetFeatures;
using Entitlements.Domain.Interfaces;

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
        var (items, totalCount) = await _repository.GetProjectedPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            _projection.Expression,
            ct
        );

        // Encrypt IDs post-materialization (projections select raw GUIDs from database)
        var encryptedItems = items
            .Select(f => f with { Id = _idEncryption.Encrypt(Guid.Parse(f.Id)) })
            .ToList();

        return new PagedResult<FeatureListResponse>(
            encryptedItems,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

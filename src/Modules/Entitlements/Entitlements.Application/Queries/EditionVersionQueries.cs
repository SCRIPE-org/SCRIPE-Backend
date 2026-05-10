using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>Get all versions for an edition.</summary>
public sealed record GetEditionVersionsQuery(string EditionId)
    : IQuery<List<EditionVersionListResponse>>,
        ICacheable
{
    public string CacheKey => $"EditionVersions:{EditionId}";
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(5);
}

/// <summary>Handler for GetEditionVersionsQuery.</summary>
public sealed class GetEditionVersionsQueryHandler
    : IQueryHandler<GetEditionVersionsQuery, List<EditionVersionListResponse>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionVersionsQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<EditionVersionListResponse>>> Handle(
        GetEditionVersionsQuery request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound("INVALID_ID", "Invalid edition ID.");

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound("NOT_FOUND", "Edition not found.");

        var versions = edition
            .Versions.Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new EditionVersionListResponse(
                _idEncryption.Encrypt(v.Id),
                v.VersionNumber,
                v.ChangeNotes,
                v.RolloutStrategy.ToString(),
                v.Status.ToString(),
                v.ScheduledAt,
                v.CompletedAt,
                v.CanaryPercentage,
                v.PricingSnapshotJson,
                v.CreatedAt
            ))
            .ToList();

        return versions;
    }
}

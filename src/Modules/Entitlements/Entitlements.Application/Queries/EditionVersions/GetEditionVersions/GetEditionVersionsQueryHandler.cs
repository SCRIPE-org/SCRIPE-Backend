using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.EditionVersions.GetEditionVersions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.EditionVersions.GetEditionVersions;

/// <summary>Handler for GetEditionVersionsQuery.</summary>
/// <summary>
/// Represents the GetEditionVersionsQueryHandler type.
/// </summary>
public sealed class GetEditionVersionsQueryHandler
    : IRequestHandler<GetEditionVersionsQuery, Result<List<EditionVersionListResponse>>>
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
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound("INVALID_ID", "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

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

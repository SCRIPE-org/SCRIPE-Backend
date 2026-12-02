using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;

/// <summary>Handler for CreateEditionVersionCommand — creates a draft version with feature snapshot.</summary>
/// <summary>
/// Represents the CreateEditionVersionCommandHandler type.
/// </summary>
public sealed class CreateEditionVersionCommandHandler
    : IRequestHandler<CreateEditionVersionCommand, Result<string>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateEditionVersionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateEditionVersionCommand request,
        CancellationToken ct
    )
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );
        var editionId = decryptedEditionId.Value;

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        // Build feature snapshot: featureId (raw GUID) â†’ value
        Dictionary<string, string> featureSnapshot;

        if (request.FeatureValues != null && request.FeatureValues.Count > 0)
        {
            // Frontend sends featureName â†’ value. We resolve to featureId â†’ value
            // using the edition's current feature list (which has Feature nav loaded).
            var nameToId = edition
                .Features.Where(f => !f.IsDeleted && f.Feature != null)
                .ToDictionary(f => f.Feature.Name, f => f.FeatureId);

            featureSnapshot = new Dictionary<string, string>();
            foreach (var (featureName, value) in request.FeatureValues)
            {
                if (nameToId.TryGetValue(featureName, out var featureId))
                {
                    featureSnapshot[featureId.ToString()] = value;
                }
            }
        }
        else
        {
            // Fallback: snapshot current edition features (backward compat)
            featureSnapshot = edition
                .Features.Where(f => !f.IsDeleted)
                .ToDictionary(f => f.FeatureId.ToString(), f => f.Value);
        }

        var snapshotJson = JsonSerializer.Serialize(featureSnapshot);

        // Determine next version number
        var nextVersion = edition.CurrentVersion + 1;

        var version = new EditionVersion
        {
            Id = Guid.NewGuid(),
            EditionId = editionId,
            VersionNumber = nextVersion,
            ChangeNotes = request.ChangeNotes,
            RolloutStrategy = RolloutStrategy.Immediate,
            Status = RolloutStatus.Draft,
            FeatureValuesJson = snapshotJson,
            // â”€â”€ Pricing Snapshot (Stripe-style immutable price versioning) â”€â”€
            PricingSnapshotJson =
                request.PricingSnapshot != null && request.PricingSnapshot.Count > 0
                    ? JsonSerializer.Serialize(request.PricingSnapshot)
                    : null,
            PublishedBy = _currentUser.Id,
        };

        await _editionRepo.AddVersionAsync(version, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(version.Id);
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Editions.RemoveEditionFeature;

/// <summary>
/// Handles removal of a feature value from an edition.
/// </summary>
public sealed class RemoveEditionFeatureCommandHandler
    : IRequestHandler<RemoveEditionFeatureCommand, Result>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _localizer;

    /// <summary>
    /// Creates a handler for removing edition feature overrides.
    /// </summary>
    public RemoveEditionFeatureCommandHandler(
        IEditionRepository editionRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _localizer = localizer;
    }

    /// <summary>
    /// Soft-removes the edition feature row and invalidates effective-feature cache.
    /// </summary>
    public async Task<Result> Handle(
        RemoveEditionFeatureCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        var decryptedFeatureId = _idEncryption.TryDecrypt(request.FeatureId);
        if (
            decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
            || decryptedFeatureId is null
            || decryptedFeatureId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition or feature ID.");
        var editionId = decryptedEditionId.Value;
        var featureId = decryptedFeatureId.Value;

        var featureExists = await _featureRepo.ExistsAsync(
            f => f.Id == featureId,
            cancellationToken
        );
        if (!featureExists)
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("feature"));

        var edition = await _editionRepo.GetWithFeaturesTrackedAsync(editionId, cancellationToken);
        if (edition is null)
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_localizer);

        var editionFeature = edition.Features.FirstOrDefault(ef =>
            ef.FeatureId == featureId && !ef.IsDeleted
        );

        if (editionFeature is null)
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("edition feature"));

        editionFeature.IsDeleted = true;
        editionFeature.IsActive = false;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _featureCache.InvalidateAll();

        return Result.Success();
    }
}

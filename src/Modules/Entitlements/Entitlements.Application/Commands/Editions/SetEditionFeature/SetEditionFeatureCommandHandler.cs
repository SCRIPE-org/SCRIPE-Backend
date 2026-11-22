using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Editions.SetEditionFeature;

/// <summary>Handler for SetEditionFeatureCommand.</summary>
/// <summary>
/// Represents the SetEditionFeatureCommandHandler type.
/// </summary>
public sealed class SetEditionFeatureCommandHandler
    : IRequestHandler<SetEditionFeatureCommand, Result>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;

    public SetEditionFeatureCommandHandler(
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
        _l = localizer;
    }

    public async Task<Result> Handle(SetEditionFeatureCommand request, CancellationToken ct)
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

        var editionExists = await _editionRepo.ExistsAsync(e => e.Id == editionId, ct);
        if (!editionExists)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition is { IsInternal: true })
            return InternalProtectionGuard.ForbiddenEdition(_l);

        var featureExists = await _featureRepo.ExistsAsync(f => f.Id == featureId, ct);
        if (!featureExists)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        await _editionRepo.UpsertFeatureValueAsync(
            editionId,
            featureId,
            request.Value,
            request.DisplayLabelEn,
            request.DisplayLabelAr,
            request.IsHighlight,
            request.HighlightOrder,
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for all tenants on this edition
        _featureCache.InvalidateAll();

        return Result.Success();
    }
}

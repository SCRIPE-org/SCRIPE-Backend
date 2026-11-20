using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Promotions.CreateEditionPromotion;
using Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;

/// <summary>
/// Updates a promotion and re-evaluates Stripe-sync eligibility (§2.4 / U16).
///
/// When an edition is flipped to self-service (or when promo attributes change),
/// the SyncStatus is re-assessed:
///   - If now syncable and previously NotSyncable → SyncStatus = Pending (nightly job will push)
///   - If no longer syncable → SyncStatus = NotSyncable, SyncError = reason
///   - If already Synced/Pending and still syncable → SyncStatus stays unchanged (except
///     re-activating an archived promotion sets it back to Pending)
/// </summary>
public sealed class UpdateEditionPromotionCommandHandler
    : IRequestHandler<UpdateEditionPromotionCommand, Result>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionPromotionCommandHandler(
        IEditionPromotionRepository promoRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _promoRepo = promoRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionPromotionCommand request, CancellationToken ct)
    {
        var decryptedPromoId = _idEncryption.TryDecrypt(request.PromotionId);
        if (decryptedPromoId is null || decryptedPromoId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion ID.");
        var promoId = decryptedPromoId.Value;

        var promo = await _promoRepo.GetByIdAsync(promoId, ct);
        if (promo == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        // Load the edition to re-evaluate sync eligibility after the update
        var edition = await _editionRepo.GetByIdAsync(promo.EditionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        // ── Apply Updates ──
        if (request.Name != null)
            promo.Name = request.Name;
        if (request.Description != null)
            promo.Description = request.Description;
        if (request.IsActive.HasValue)
            promo.IsActive = request.IsActive.Value;
        if (request.ValidUntil.HasValue)
            promo.ValidUntil = request.ValidUntil;
        if (request.MaxRedemptions.HasValue)
            promo.MaxRedemptions = request.MaxRedemptions;

        // ── §2.4 Re-Evaluate Stripe Sync Status ──
        // Any change to the promotion (or its edition's self-service flag) may change eligibility.
        var newSyncStatus = CreateEditionPromotionCommandHandler.DetermineInitialSyncStatus(
            edition,
            promo.Type,
            promo.DiscountCurrency,
            promo.ApplicableCycle,
            promo.DurationType
        );

        if (newSyncStatus == PromoSyncStatus.NotSyncable)
        {
            // Became ineligible (or was already ineligible — record the reason)
            promo.SyncStatus = PromoSyncStatus.NotSyncable;
            promo.SyncError = CreateEditionPromotionCommandHandler.BuildNotSyncableReason(
                edition,
                promo.Type,
                promo.DiscountCurrency,
                promo.ApplicableCycle
            );
        }
        else
        {
            // Edition IS self-service + eligible — re-queue for sync if:
            //   - Was previously NotSyncable (newly eligible)
            //   - Was Synced but is being re-activated (IsActive toggled back on)
            //   - Attributes relevant to Stripe changed (MaxRedemptions, ValidUntil)
            var wasNotSyncable = promo.SyncStatus == PromoSyncStatus.NotSyncable;
            var wasReactivated =
                request.IsActive == true && promo.SyncStatus == PromoSyncStatus.Synced;
            var stripeRelevantFieldChanged =
                request.MaxRedemptions.HasValue || request.ValidUntil.HasValue;

            if (wasNotSyncable || wasReactivated || stripeRelevantFieldChanged)
            {
                promo.SyncStatus = PromoSyncStatus.Pending;
                promo.SyncError = null;
            }
            // else: Pending/Synced/Failed → leave as-is; nightly reconcile handles it
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

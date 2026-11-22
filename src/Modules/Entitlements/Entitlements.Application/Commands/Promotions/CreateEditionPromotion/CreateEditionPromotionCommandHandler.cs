using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Promotions.CreateEditionPromotion;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Promotions.CreateEditionPromotion;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateEditionPromotion"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateEditionPromotionCommandHandler
    : IRequestHandler<CreateEditionPromotionCommand, Result<string>>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateEditionPromotionCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateEditionPromotionCommand request,
        CancellationToken ct
    )
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        if (!Enum.TryParse<PromotionType>(request.Type, ignoreCase: true, out var promoType))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Invalid promotion type. Use 'Percentage' or 'FixedAmount'."
            );

        if (request.DiscountValue <= 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Discount value must be greater than 0."
            );

        if (promoType == PromotionType.Percentage && request.DiscountValue > 100)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Percentage discount cannot exceed 100."
            );

        // ── DiscountCurrency (FixedAmount) ──
        Currency? discountCurrency = null;
        if (promoType == PromotionType.FixedAmount)
        {
            if (string.IsNullOrEmpty(request.DiscountCurrency))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Currency is required for fixed amount discounts."
                );
            if (
                !Enum.TryParse<Currency>(request.DiscountCurrency, ignoreCase: true, out var parsed)
            )
                return Error.Validation(ErrorCodes.ValidationFailed, "Invalid discount currency.");
            discountCurrency = parsed;
        }

        // ── DurationType + DurationMonths (§2.4) ──
        var durationType = PromotionDurationType.Once; // default
        if (!string.IsNullOrWhiteSpace(request.DurationType))
        {
            if (
                !Enum.TryParse<PromotionDurationType>(
                    request.DurationType,
                    ignoreCase: true,
                    out durationType
                )
            )
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid duration type. Use 'Once', 'Forever', or 'Months'."
                );
        }

        if (
            durationType == PromotionDurationType.Months
            && (!request.DurationMonths.HasValue || request.DurationMonths <= 0)
        )
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "DurationMonths is required and must be greater than 0 when DurationType is 'Months'."
            );

        // ── ApplicableCycle ──
        BillingCycle? applicableCycle = null;
        if (!string.IsNullOrEmpty(request.ApplicableCycle))
        {
            if (
                !Enum.TryParse<BillingCycle>(
                    request.ApplicableCycle,
                    ignoreCase: true,
                    out var cycle
                )
            )
                return Error.Validation(ErrorCodes.ValidationFailed, "Invalid billing cycle.");
            applicableCycle = cycle;
        }

        // ── §2.4 Stripe-Sync Eligibility Validation (self-service editions) ──
        // These are hard rejections, not just sync-status downgrades.
        if (edition.IsSelfServiceEnabled && !edition.IsContactSalesOnly)
        {
            // R12: ApplicableCycle is not representable in Stripe v1 coupon API
            if (applicableCycle.HasValue)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "ApplicableCycle cannot be set for promotions on self-service editions. "
                        + "Stripe v1 coupons apply to all billing cycles. Remove the cycle restriction, "
                        + "or use a contact-sales edition for cycle-specific discounts."
                );

            // DurationType=Months without DurationMonths (already caught above but guarded here for self-service clarity)
            if (
                durationType == PromotionDurationType.Months
                && (!request.DurationMonths.HasValue || request.DurationMonths <= 0)
            )
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "DurationMonths is required when DurationType is 'Months' for self-service editions."
                );

            // FixedAmount must have a resolvable currency for Stripe coupon creation
            if (promoType == PromotionType.FixedAmount && discountCurrency == null)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "FixedAmount promotions on self-service editions must specify a DiscountCurrency "
                        + "so Stripe can create the coupon."
                );
        }

        // ── Unique promo code per edition (including soft-deleted — Oracle filtered-index workaround) ──
        if (!string.IsNullOrEmpty(request.PromoCode))
        {
            var existing = await _promoRepo.GetByPromoCodeIncludingDeletedAsync(
                editionId,
                request.PromoCode,
                ct
            );
            if (existing != null)
            {
                if (existing.IsDeleted)
                {
                    // Hard-delete the soft-deleted conflict to allow re-creation
                    await _promoRepo.HardDeleteAsync(existing.Id, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                }
                else
                {
                    return Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        $"Promo code '{request.PromoCode}' already exists for this edition."
                    );
                }
            }
        }

        // ── Determine initial SyncStatus (§2.4 / U16) ──
        var syncStatus = DetermineInitialSyncStatus(
            edition,
            promoType,
            discountCurrency,
            applicableCycle,
            durationType
        );

        var promotion = new EditionPromotion
        {
            Id = Guid.NewGuid(),
            EditionId = editionId,
            Name = request.Name,
            Description = request.Description,
            Type = promoType,
            DiscountValue = request.DiscountValue,
            DiscountCurrency = discountCurrency,
            DurationType = durationType,
            DurationMonths =
                durationType == PromotionDurationType.Months ? request.DurationMonths : null,
            DurationDays = request.DurationDays, // legacy — stored but not read
            ApplicableCycle = applicableCycle,
            PromoCode = request.PromoCode?.Trim().ToUpperInvariant(),
            RequiresCode = request.RequiresCode,
            ValidFrom = request.ValidFrom,
            ValidUntil = request.ValidUntil,
            MaxRedemptions = request.MaxRedemptions,
            CurrentRedemptions = 0,
            FirstTimeOnly = request.FirstTimeOnly,
            IsActive = true,
            SyncStatus = syncStatus,
            SyncError =
                syncStatus == PromoSyncStatus.NotSyncable
                    ? BuildNotSyncableReason(edition, promoType, discountCurrency, applicableCycle)
                    : null,
        };

        await _promoRepo.AddAsync(promotion, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(promotion.Id);
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Helpers — sync eligibility (shared logic mirrored in Update handler)
    // ──────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Evaluates whether a promotion on this edition can be synced to Stripe (§2.4 / R12).
    /// Returns Pending if syncable (nightly job will push), NotSyncable otherwise.
    /// </summary>
    internal static PromoSyncStatus DetermineInitialSyncStatus(
        Edition edition,
        PromotionType type,
        Currency? discountCurrency,
        BillingCycle? applicableCycle,
        PromotionDurationType durationType
    )
    {
        // Free / Ultimate / contact-sales editions never sync
        if (!edition.IsSelfServiceEnabled || edition.IsContactSalesOnly)
            return PromoSyncStatus.NotSyncable;

        // ApplicableCycle is not representable in Stripe v1 coupon API
        if (applicableCycle.HasValue)
            return PromoSyncStatus.NotSyncable;

        // FixedAmount without currency can't create a Stripe coupon
        if (type == PromotionType.FixedAmount && discountCurrency == null)
            return PromoSyncStatus.NotSyncable;

        return PromoSyncStatus.Pending;
    }

    internal static string BuildNotSyncableReason(
        Edition edition,
        PromotionType type,
        Currency? discountCurrency,
        BillingCycle? applicableCycle
    )
    {
        if (!edition.IsSelfServiceEnabled)
            return "Edition is not self-service — promotions are not synced to Stripe.";
        if (edition.IsContactSalesOnly)
            return "Contact-sales editions are not synced to Stripe.";
        if (applicableCycle.HasValue)
            return "ApplicableCycle is set — not representable in Stripe v1 coupon API.";
        if (type == PromotionType.FixedAmount && discountCurrency == null)
            return "FixedAmount discount requires DiscountCurrency to be set.";
        return "Not eligible for Stripe sync.";
    }
}

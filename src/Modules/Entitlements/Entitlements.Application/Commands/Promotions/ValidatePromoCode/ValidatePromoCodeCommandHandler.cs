using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Promotions.ValidatePromoCode;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Promotions.ValidatePromoCode;

/// <summary>
/// Executes the business operations for processing the <see cref="ValidatePromoCode"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ValidatePromoCodeCommandHandler
    : IRequestHandler<ValidatePromoCodeCommand, Result<PromoCodeValidationResult>>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public ValidatePromoCodeCommandHandler(
        IEditionPromotionRepository promoRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _promoRepo = promoRepo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<PromoCodeValidationResult>> Handle(
        ValidatePromoCodeCommand request,
        CancellationToken ct
    )
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

        var promo = await _promoRepo.GetByPromoCodeAsync(editionId, request.PromoCode, ct);

        if (promo == null)
            return new PromoCodeValidationResult(
                IsValid: false,
                ErrorCode: "PROMO_INVALID",
                ErrorMessage: _l["PromoCode.Invalid"],
                PromotionName: null,
                DiscountType: null,
                DiscountValue: 0,
                DiscountCurrency: null,
                DurationDays: 0
            );

        // Check validity dates
        var now = DateTime.UtcNow;
        if (promo.ValidFrom.HasValue && now < promo.ValidFrom.Value)
            return new PromoCodeValidationResult(
                IsValid: false,
                ErrorCode: "PROMO_NOT_STARTED",
                ErrorMessage: _l["PromoCode.NotStarted"],
                PromotionName: null,
                DiscountType: null,
                DiscountValue: 0,
                DiscountCurrency: null,
                DurationDays: 0
            );

        if (promo.ValidUntil.HasValue && now > promo.ValidUntil.Value)
            return new PromoCodeValidationResult(
                IsValid: false,
                ErrorCode: "PROMO_EXPIRED",
                ErrorMessage: _l["PromoCode.Expired"],
                PromotionName: null,
                DiscountType: null,
                DiscountValue: 0,
                DiscountCurrency: null,
                DurationDays: 0
            );

        // Check max redemptions
        if (promo.MaxRedemptions.HasValue && promo.CurrentRedemptions >= promo.MaxRedemptions.Value)
            return new PromoCodeValidationResult(
                IsValid: false,
                ErrorCode: "PROMO_LIMIT_REACHED",
                ErrorMessage: _l["PromoCode.LimitReached"],
                PromotionName: null,
                DiscountType: null,
                DiscountValue: 0,
                DiscountCurrency: null,
                DurationDays: 0
            );

        return new PromoCodeValidationResult(
            IsValid: true,
            ErrorCode: null,
            ErrorMessage: null,
            PromotionName: promo.Name,
            DiscountType: promo.Type.ToString(),
            DiscountValue: promo.DiscountValue,
            DiscountCurrency: promo.DiscountCurrency?.ToString(),
            DurationDays: promo.DurationDays
        );
    }
}

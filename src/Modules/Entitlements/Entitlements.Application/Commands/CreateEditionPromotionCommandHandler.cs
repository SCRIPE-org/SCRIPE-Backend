using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// CREATE PROMOTION HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class CreateEditionPromotionCommandHandler
    : ICommandHandler<CreateEditionPromotionCommand, string>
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
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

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

        // Validate unique promo code per edition (including soft-deleted â€” Oracle doesn't support filtered unique indexes)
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

        var promotion = new EditionPromotion
        {
            Id = Guid.NewGuid(),
            EditionId = editionId,
            Name = request.Name,
            Description = request.Description,
            Type = promoType,
            DiscountValue = request.DiscountValue,
            DiscountCurrency = discountCurrency,
            DurationDays = request.DurationDays,
            ApplicableCycle = applicableCycle,
            PromoCode = request.PromoCode?.Trim().ToUpperInvariant(),
            RequiresCode = request.RequiresCode,
            ValidFrom = request.ValidFrom,
            ValidUntil = request.ValidUntil,
            MaxRedemptions = request.MaxRedemptions,
            CurrentRedemptions = 0,
            FirstTimeOnly = request.FirstTimeOnly,
            IsActive = true,
        };

        await _promoRepo.AddAsync(promotion, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(promotion.Id);
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

// ═══════════════════════════════════════════════════════════════
// CREATE PROMOTION HANDLER
// ═══════════════════════════════════════════════════════════════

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

        // Validate unique promo code per edition (including soft-deleted — Oracle doesn't support filtered unique indexes)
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

// ═══════════════════════════════════════════════════════════════
// UPDATE PROMOTION HANDLER
// ═══════════════════════════════════════════════════════════════

public sealed class UpdateEditionPromotionCommandHandler
    : ICommandHandler<UpdateEditionPromotionCommand>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionPromotionCommandHandler(
        IEditionPromotionRepository promoRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _promoRepo = promoRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionPromotionCommand request, CancellationToken ct)
    {
        var promoId = _idEncryption.Decrypt(request.PromotionId);
        if (promoId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion ID.");

        var promo = await _promoRepo.GetByIdAsync(promoId, ct);
        if (promo == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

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

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// DELETE PROMOTION HANDLER
// ═══════════════════════════════════════════════════════════════

public sealed class DeleteEditionPromotionCommandHandler
    : ICommandHandler<DeleteEditionPromotionCommand>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteEditionPromotionCommandHandler(
        IEditionPromotionRepository promoRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _promoRepo = promoRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteEditionPromotionCommand request, CancellationToken ct)
    {
        var promoId = _idEncryption.Decrypt(request.PromotionId);
        if (promoId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion ID.");

        await _promoRepo.DeleteAsync(promoId, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// VALIDATE PROMO CODE HANDLER
// ═══════════════════════════════════════════════════════════════

public sealed class ValidatePromoCodeCommandHandler
    : ICommandHandler<ValidatePromoCodeCommand, PromoCodeValidationResult>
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
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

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

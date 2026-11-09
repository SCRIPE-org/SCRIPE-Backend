using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateTenantPlanPromotion"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateTenantPlanPromotionCommandHandler
    : IRequestHandler<CreateTenantPlanPromotionCommand, Result<string>>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public CreateTenantPlanPromotionCommandHandler(
        ITenantPlanPromotionRepository promos,
        ITenantPlanRepository plans,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer l
    )
    {
        _promos = promos;
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _l = l;
    }

    public async Task<Result<string>> Handle(
        CreateTenantPlanPromotionCommand request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var code = request.Code.Trim().ToUpperInvariant();

        if (await _promos.CodeExistsAsync(tenantId, code, null, ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Code" }]
            );

        if (!Enum.TryParse<PromotionType>(request.DiscountType, true, out var discountType))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "DiscountType" }]
            );

        Guid? tenantPlanId = null;
        if (request.TenantPlanId != null)
        {
            var decryptedTenantPlanId = _enc.TryDecrypt(request.TenantPlanId);
            if (decryptedTenantPlanId is null || decryptedTenantPlanId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant plan ID.");
            var plan = await _plans.GetByIdAsync(decryptedTenantPlanId.Value, ct);
            if (plan == null || plan.TenantId != tenantId)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant plan"));
            tenantPlanId = decryptedTenantPlanId.Value;
        }

        var promo = new TenantPlanPromotion
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TenantPlanId = tenantPlanId,
            Code = code,
            Description = request.Description?.Trim(),
            DiscountType = discountType,
            DiscountValue = request.DiscountValue,
            MaxRedemptions = request.MaxRedemptions,
            CurrentRedemptions = 0,
            StartsAt = request.StartsAt,
            ExpiresAt = request.ExpiresAt,
            IsActive = true,
            MinimumAmount = request.MinimumAmount,
            ApplicableCycles = request.ApplicableCycles?.Trim(),
            IsAutoApplied = request.IsAutoApplied,
            IsStackable = request.IsStackable,
            CreatedAt = DateTime.UtcNow,
        };

        await _promos.AddAsync(promo, ct);
        await _uow.SaveChangesAsync(ct);
        return _enc.Encrypt(promo.Id);
    }
}

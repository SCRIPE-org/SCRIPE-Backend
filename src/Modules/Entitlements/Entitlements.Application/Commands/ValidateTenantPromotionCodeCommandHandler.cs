using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// VALIDATE PROMOTION CODE
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

public sealed class ValidateTenantPromotionCodeCommandHandler
    : ICommandHandler<ValidateTenantPromotionCodeCommand, TenantPlanPromotionResponse>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public ValidateTenantPromotionCodeCommandHandler(
        ITenantPlanPromotionRepository promos, IIdEncryptionService enc, ILocalizer l)
    { _promos = promos; _enc = enc; _l = l; }

    public async Task<Result<TenantPlanPromotionResponse>> Handle(
        ValidateTenantPromotionCodeCommand request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var code = request.Code.Trim().ToUpperInvariant();

        var promo = await _promos.GetByCodeAsync(tenantId, code, ct);
        if (promo == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion code"));

        var now = DateTime.UtcNow;
        var isValid = promo.IsActive
            && now >= promo.StartsAt
            && (promo.ExpiresAt == null || now <= promo.ExpiresAt)
            && (promo.MaxRedemptions == null || promo.CurrentRedemptions < promo.MaxRedemptions);

        // If plan-specific promo, verify it matches
        if (isValid && promo.TenantPlanId != null && request.TenantPlanId != null)
        {
            var requestedPlanId = _enc.Decrypt(request.TenantPlanId);
            if (promo.TenantPlanId != requestedPlanId)
                isValid = false;
        }

        return new TenantPlanPromotionResponse(
            _enc.Encrypt(promo.Id), _enc.Encrypt(promo.TenantId),
            promo.TenantPlanId != null ? _enc.Encrypt(promo.TenantPlanId.Value) : null,
            promo.TenantPlan?.Name,
            promo.Code, promo.Description,
            promo.DiscountType.ToString(), promo.DiscountValue,
            promo.MaxRedemptions, promo.CurrentRedemptions,
            promo.StartsAt, promo.ExpiresAt,
            promo.IsActive, promo.MinimumAmount, promo.ApplicableCycles,
            promo.IsAutoApplied, promo.IsStackable, isValid,
            promo.CreatedAt, promo.ModifiedAt
        );
    }
}

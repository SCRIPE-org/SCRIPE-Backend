using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;

/// <summary>
/// Executes the business operations for processing the <see cref="ValidateTenantPromotionCode"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ValidateTenantPromotionCodeCommandHandler
    : IRequestHandler<ValidateTenantPromotionCodeCommand, Result<TenantPlanPromotionResponse>>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly ITenantInfoResolver? _tenantInfo;

    public ValidateTenantPromotionCodeCommandHandler(
        ITenantPlanPromotionRepository promos,
        IIdEncryptionService enc,
        ILocalizer l,
        ICurrentUser? currentUser = null,
        IRlsElevationScope? rlsElevation = null,
        ITenantInfoResolver? tenantInfo = null
    )
    {
        _promos = promos;
        _enc = enc;
        _l = l;
        _currentUser = currentUser;
        _rlsElevation = rlsElevation;
        _tenantInfo = tenantInfo;
    }

    public async Task<Result<TenantPlanPromotionResponse>> Handle(
        ValidateTenantPromotionCodeCommand request,
        CancellationToken ct
    )
    {
        var isAnonymousStorefront = _currentUser?.IsAuthenticated != true;

        using var rlsScope = isAnonymousStorefront
            ? _rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "ValidateTenantPromotionCodeCommandHandler.Handle"
            )
            : null;

        Guid tenantId;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
            if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            tenantId = decryptedTenantId.Value;
        }
        else if (
            isAnonymousStorefront
            && !string.IsNullOrWhiteSpace(request.TenantCode)
            && _tenantInfo is not null
        )
        {
            var tenant = await _tenantInfo.GetByCodeAsync(request.TenantCode.Trim(), ct);
            if (tenant is null)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion code"));
            tenantId = tenant.Id;
        }
        else
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        }

        if (
            !isAnonymousStorefront
            && _currentUser?.EffectiveTenantId is Guid callerTenantId
            && callerTenantId != tenantId
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, "You do not have access to this tenant.");
        }

        var code = request.Code.Trim().ToUpperInvariant();

        var promo = await _promos.GetByCodeAsync(tenantId, code, ct);
        if (promo == null || (isAnonymousStorefront && !promo.IsActive))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion code"));

        var now = DateTime.UtcNow;
        var isValid =
            promo.IsActive
            && now >= promo.StartsAt
            && (promo.ExpiresAt == null || now <= promo.ExpiresAt)
            && (promo.MaxRedemptions == null || promo.CurrentRedemptions < promo.MaxRedemptions);

        // If plan-specific promo, verify it matches
        if (isValid && promo.TenantPlanId != null && request.TenantPlanId != null)
        {
            var requestedPlanId = _enc.TryDecrypt(request.TenantPlanId);
            if (requestedPlanId is null || promo.TenantPlanId != requestedPlanId)
                isValid = false;
        }

        return new TenantPlanPromotionResponse(
            _enc.Encrypt(promo.Id),
            _enc.Encrypt(promo.TenantId),
            promo.TenantPlanId != null ? _enc.Encrypt(promo.TenantPlanId.Value) : null,
            promo.TenantPlan?.Name,
            promo.Code,
            promo.Description,
            promo.DiscountType.ToString(),
            promo.DiscountValue,
            promo.MaxRedemptions,
            promo.CurrentRedemptions,
            promo.StartsAt,
            promo.ExpiresAt,
            promo.IsActive,
            promo.MinimumAmount,
            promo.ApplicableCycles,
            promo.IsAutoApplied,
            promo.IsStackable,
            isValid,
            promo.CreatedAt,
            promo.ModifiedAt
        );
    }
}

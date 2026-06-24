using Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateTenantPlanPromotion"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateTenantPlanPromotionCommandHandler
    : IRequestHandler<UpdateTenantPlanPromotionCommand, Result>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public UpdateTenantPlanPromotionCommandHandler(
        ITenantPlanPromotionRepository promos, IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow, ILocalizer l)
    { _promos = promos; _enc = enc; _uow = uow; _l = l; }

    public async Task<Result> Handle(UpdateTenantPlanPromotionCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);
        var code = request.Code.Trim().ToUpperInvariant();

        var promo = await _promos.GetByIdAsync(id, ct);
        if (promo == null || promo.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        if (await _promos.CodeExistsAsync(tenantId, code, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Code" }]);

        if (!Enum.TryParse<PromotionType>(request.DiscountType, true, out var discountType))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "DiscountType" }]);

        promo.TenantPlanId = request.TenantPlanId != null ? _enc.Decrypt(request.TenantPlanId) : null;
        promo.Code = code;
        promo.Description = request.Description?.Trim();
        promo.DiscountType = discountType;
        promo.DiscountValue = request.DiscountValue;
        promo.MaxRedemptions = request.MaxRedemptions;
        promo.StartsAt = request.StartsAt;
        promo.ExpiresAt = request.ExpiresAt;
        promo.IsActive = request.IsActive;
        promo.MinimumAmount = request.MinimumAmount;
        promo.ApplicableCycles = request.ApplicableCycles?.Trim();
        promo.IsAutoApplied = request.IsAutoApplied;
        promo.IsStackable = request.IsStackable;
        promo.ModifiedAt = DateTime.UtcNow;

        _promos.Update(promo);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

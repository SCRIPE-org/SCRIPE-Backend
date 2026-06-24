using Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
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
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public CreateTenantPlanPromotionCommandHandler(
        ITenantPlanPromotionRepository promos, IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow, ILocalizer l)
    { _promos = promos; _enc = enc; _uow = uow; _l = l; }

    public async Task<Result<string>> Handle(CreateTenantPlanPromotionCommand request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var code = request.Code.Trim().ToUpperInvariant();

        if (await _promos.CodeExistsAsync(tenantId, code, null, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Code" }]);

        if (!Enum.TryParse<PromotionType>(request.DiscountType, true, out var discountType))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "DiscountType" }]);

        var promo = new TenantPlanPromotion
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TenantPlanId = request.TenantPlanId != null ? _enc.Decrypt(request.TenantPlanId) : null,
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

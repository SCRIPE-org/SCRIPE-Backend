using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// CREATE TENANT PLAN PROMOTION
// ──────────────────────────────────────────────────────────────────

public sealed class CreateTenantPlanPromotionCommandHandler
    : ICommandHandler<CreateTenantPlanPromotionCommand, string>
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

// ──────────────────────────────────────────────────────────────────
// UPDATE TENANT PLAN PROMOTION
// ──────────────────────────────────────────────────────────────────

public sealed class UpdateTenantPlanPromotionCommandHandler
    : ICommandHandler<UpdateTenantPlanPromotionCommand>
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

// ──────────────────────────────────────────────────────────────────
// DELETE TENANT PLAN PROMOTION
// ──────────────────────────────────────────────────────────────────

public sealed class DeleteTenantPlanPromotionCommandHandler
    : ICommandHandler<DeleteTenantPlanPromotionCommand>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public DeleteTenantPlanPromotionCommandHandler(
        ITenantPlanPromotionRepository promos, IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow, ILocalizer l)
    { _promos = promos; _enc = enc; _uow = uow; _l = l; }

    public async Task<Result> Handle(DeleteTenantPlanPromotionCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var promo = await _promos.GetByIdAsync(id, ct);
        if (promo == null || promo.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        _promos.Delete(promo);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ──────────────────────────────────────────────────────────────────
// VALIDATE PROMOTION CODE
// ──────────────────────────────────────────────────────────────────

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

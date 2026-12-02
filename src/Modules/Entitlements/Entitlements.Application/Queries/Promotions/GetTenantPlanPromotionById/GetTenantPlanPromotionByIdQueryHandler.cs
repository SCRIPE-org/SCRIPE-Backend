using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Promotions.GetTenantPlanPromotionById;

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantPlanPromotionById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantPlanPromotionByIdQueryHandler
    : IRequestHandler<GetTenantPlanPromotionByIdQuery, Result<TenantPlanPromotionResponse>>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantPlanPromotionByIdQueryHandler(
        ITenantPlanPromotionRepository promos,
        IIdEncryptionService enc,
        ILocalizer l
    )
    {
        _promos = promos;
        _enc = enc;
        _l = l;
    }

    public async Task<Result<TenantPlanPromotionResponse>> Handle(
        GetTenantPlanPromotionByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid promotion or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var promo = await _promos.GetByIdAsync(id, ct);
        if (promo == null || promo.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        var now = DateTime.UtcNow;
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
            IsValid: promo.IsActive
                && now >= promo.StartsAt
                && (promo.ExpiresAt == null || now <= promo.ExpiresAt)
                && (
                    promo.MaxRedemptions == null || promo.CurrentRedemptions < promo.MaxRedemptions
                ),
            promo.CreatedAt,
            promo.ModifiedAt
        );
    }
}

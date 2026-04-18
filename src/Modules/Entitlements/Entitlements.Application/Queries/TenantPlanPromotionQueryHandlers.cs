using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

public sealed class GetTenantPlanPromotionsQueryHandler
    : IQueryHandler<GetTenantPlanPromotionsQuery, PagedResult<TenantPlanPromotionListResponse>>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;

    public GetTenantPlanPromotionsQueryHandler(
        ITenantPlanPromotionRepository promos, IIdEncryptionService enc)
    { _promos = promos; _enc = enc; }

    public async Task<Result<PagedResult<TenantPlanPromotionListResponse>>> Handle(
        GetTenantPlanPromotionsQuery request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, total) = await _promos.GetPagedAsync(
            tenantId, request.Page, pageSize, request.Search, ct);

        var now = DateTime.UtcNow;
        var dtos = items.Select(p => new TenantPlanPromotionListResponse(
            _enc.Encrypt(p.Id), p.Code,
            p.TenantPlan?.Name,
            p.DiscountType.ToString(), p.DiscountValue,
            p.MaxRedemptions, p.CurrentRedemptions,
            p.StartsAt, p.ExpiresAt, p.IsActive, p.IsAutoApplied,
            IsValid: p.IsActive && now >= p.StartsAt
                && (p.ExpiresAt == null || now <= p.ExpiresAt)
                && (p.MaxRedemptions == null || p.CurrentRedemptions < p.MaxRedemptions),
            p.CreatedAt
        )).ToList();

        return new PagedResult<TenantPlanPromotionListResponse>(dtos, total, request.Page, pageSize);
    }
}

public sealed class GetTenantPlanPromotionByIdQueryHandler
    : IQueryHandler<GetTenantPlanPromotionByIdQuery, TenantPlanPromotionResponse>
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantPlanPromotionByIdQueryHandler(
        ITenantPlanPromotionRepository promos, IIdEncryptionService enc, ILocalizer l)
    { _promos = promos; _enc = enc; _l = l; }

    public async Task<Result<TenantPlanPromotionResponse>> Handle(
        GetTenantPlanPromotionByIdQuery request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var promo = await _promos.GetByIdAsync(id, ct);
        if (promo == null || promo.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("promotion"));

        var now = DateTime.UtcNow;
        return new TenantPlanPromotionResponse(
            _enc.Encrypt(promo.Id), _enc.Encrypt(promo.TenantId),
            promo.TenantPlanId != null ? _enc.Encrypt(promo.TenantPlanId.Value) : null,
            promo.TenantPlan?.Name,
            promo.Code, promo.Description,
            promo.DiscountType.ToString(), promo.DiscountValue,
            promo.MaxRedemptions, promo.CurrentRedemptions,
            promo.StartsAt, promo.ExpiresAt, promo.IsActive,
            promo.MinimumAmount, promo.ApplicableCycles,
            promo.IsAutoApplied, promo.IsStackable,
            IsValid: promo.IsActive && now >= promo.StartsAt
                && (promo.ExpiresAt == null || now <= promo.ExpiresAt)
                && (promo.MaxRedemptions == null || promo.CurrentRedemptions < promo.MaxRedemptions),
            promo.CreatedAt, promo.ModifiedAt
        );
    }
}

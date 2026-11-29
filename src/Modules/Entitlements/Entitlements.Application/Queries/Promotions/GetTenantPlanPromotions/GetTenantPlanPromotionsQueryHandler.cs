using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Promotions.GetTenantPlanPromotions;

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantPlanPromotions"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantPlanPromotionsQueryHandler
    : IRequestHandler<
        GetTenantPlanPromotionsQuery,
        Result<PagedResult<TenantPlanPromotionListResponse>>
    >
{
    private readonly ITenantPlanPromotionRepository _promos;
    private readonly IIdEncryptionService _enc;

    public GetTenantPlanPromotionsQueryHandler(
        ITenantPlanPromotionRepository promos,
        IIdEncryptionService enc
    )
    {
        _promos = promos;
        _enc = enc;
    }

    public async Task<Result<PagedResult<TenantPlanPromotionListResponse>>> Handle(
        GetTenantPlanPromotionsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, total) = await _promos.GetPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            request.Search,
            ct
        );

        var now = DateTime.UtcNow;
        var dtos = items
            .Select(p => new TenantPlanPromotionListResponse(
                _enc.Encrypt(p.Id),
                p.Code,
                p.TenantPlan?.Name,
                p.DiscountType.ToString(),
                p.DiscountValue,
                p.MaxRedemptions,
                p.CurrentRedemptions,
                p.StartsAt,
                p.ExpiresAt,
                p.IsActive,
                p.IsAutoApplied,
                IsValid: p.IsActive
                    && now >= p.StartsAt
                    && (p.ExpiresAt == null || now <= p.ExpiresAt)
                    && (p.MaxRedemptions == null || p.CurrentRedemptions < p.MaxRedemptions),
                p.CreatedAt
            ))
            .ToList();

        return new PagedResult<TenantPlanPromotionListResponse>(
            dtos,
            total,
            request.Page,
            pageSize
        );
    }
}

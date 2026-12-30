using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantPlans.GetTenantPlans;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantPlans.GetTenantPlans;

// ──────────────────────────────────────────────────────────────────
// GET TENANT PLANS (Paginated)
// ──────────────────────────────────────────────────────────────────
/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantPlans"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantPlansQueryHandler
    : IRequestHandler<GetTenantPlansQuery, Result<PagedResult<TenantPlanListResponse>>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantPlansQueryHandler(
        ITenantPlanRepository plans,
        ICustomerAccountSubscriptionRepository subs,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _plans = plans;
        _subs = subs;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<PagedResult<TenantPlanListResponse>>> Handle(
        GetTenantPlansQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, total) = await _plans.GetPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            request.Search,
            request.IsActive,
            ct
        );

        var countMap = new Dictionary<Guid, int>();
        var planIds = items.Select(p => p.Id).Where(id => id != Guid.Empty).Distinct().ToList();
        if (planIds.Count > 0)
        {
            var batchedCounts = await _subs.CountActiveByPlanIdsAsync(planIds, ct);
            if (batchedCounts is IDictionary<Guid, int>)
            {
                foreach (var (planId, count) in batchedCounts)
                {
                    countMap[planId] = count;
                }
            }
            else
            {
                foreach (var planId in planIds)
                {
                    countMap[planId] = await _subs.CountActiveByPlanAsync(planId, ct);
                }
            }
        }

        var responses = items
            .Select(p => new TenantPlanListResponse(
                Id: _enc.Encrypt(p.Id),
                Name: p.Name,
                DisplayNameEn: p.DisplayNameEn,
                DisplayNameAr: p.DisplayNameAr,
                Description: p.Description,
                Tagline: p.Tagline,
                Status: p.Status.ToString(),
                IsActive: p.IsActive,
                IsPublic: p.IsPublic,
                IsRetired: p.IsRetired,
                BadgeText: p.BadgeText,
                Color: p.Color,
                MaxSubscribers: p.MaxSubscribers,
                SortOrder: p.SortOrder,
                TierLevel: p.TierLevel,
                CurrentVersion: p.CurrentVersion,
                ActiveSubscriberCount: countMap.GetValueOrDefault(p.Id, 0),
                CreatedAt: p.CreatedAt
            ))
            .ToList();

        return new PagedResult<TenantPlanListResponse>(responses, total, request.Page, pageSize);
    }
}

using Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.UserSubscriptions.GetUserSubscriptions;

/// <summary>
/// Executes read operations to resolve the <see cref="GetUserSubscriptions"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetUserSubscriptionsQueryHandler
    : IRequestHandler<GetUserSubscriptionsQuery, Result<PagedResult<UserSubscriptionListResponse>>>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly IUserInfoResolver _userInfo;

    public GetUserSubscriptionsQueryHandler(
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        IUserInfoResolver userInfo
    )
    {
        _subs = subs;
        _enc = enc;
        _userInfo = userInfo;
    }

    public async Task<Result<PagedResult<UserSubscriptionListResponse>>> Handle(
        GetUserSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var pageSize = Math.Min(request.PageSize, 100);

        UserSubscriptionStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            Enum.TryParse<UserSubscriptionStatus>(request.Status, true, out var parsed))
            statusFilter = parsed;

        Guid? planIdFilter = null;
        if (!string.IsNullOrWhiteSpace(request.PlanId))
            planIdFilter = _enc.Decrypt(request.PlanId);

        var (items, total) = await _subs.GetPagedAsync(
            tenantId, request.Page, pageSize,
            request.Search, statusFilter, planIdFilter, ct
        );

        // Batch-resolve user display names (avoids N+1 queries)
        var userIds = items.Select(s => s.UserId).Distinct();
        var userInfoMap = await _userInfo.GetByIdsAsync(userIds, ct);

        var responses = items.Select(s =>
        {
            userInfoMap.TryGetValue(s.UserId, out var userInfo);
            return new UserSubscriptionListResponse(
                Id: _enc.Encrypt(s.Id),
                UserId: _enc.Encrypt(s.UserId),
                UserName: userInfo?.Name,
                UserEmail: userInfo?.Email,
                TenantPlanId: _enc.Encrypt(s.TenantPlanId),
                PlanName: s.TenantPlan?.Name ?? string.Empty,
                Status: s.Status.ToString(),
                StartedAt: s.StartedAt,
                ExpiresAt: s.ExpiresAt,
                TrialEndsAt: s.TrialEndsAt,
                IsExpiringSoon: s.IsExpiringSoon,
                DaysRemaining: s.DaysRemaining,
                PromotionCode: s.PromotionCode,
                IsSelfService: s.IsSelfService,
                CreatedAt: s.CreatedAt
            );
        }).ToList();

        return new PagedResult<UserSubscriptionListResponse>(responses, total, request.Page, pageSize);
    }
}

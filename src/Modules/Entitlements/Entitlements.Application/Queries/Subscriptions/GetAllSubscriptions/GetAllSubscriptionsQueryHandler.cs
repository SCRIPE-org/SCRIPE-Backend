using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

/// <summary>Handler for GetAllSubscriptionsQuery — returns all active subscriptions across all tenants.</summary>
/// <summary>
/// Represents the GetAllSubscriptionsQueryHandler type.
/// </summary>
public sealed class GetAllSubscriptionsQueryHandler
    : IRequestHandler<GetAllSubscriptionsQuery, Result<List<GlobalSubscriptionItem>>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser? _currentUser;

    public GetAllSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption,
        ICurrentUser? currentUser = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<List<GlobalSubscriptionItem>>> Handle(
        GetAllSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser is null || !_currentUser.IsAuthenticated)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.");
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("subscriptions.view")
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Missing required permission: subscriptions.view."
            );
        }

        if (
            _currentUser.ClaimTenantId.HasValue
            || _currentUser.EffectiveTenantId.HasValue
            || _currentUser.IsMembershipContext
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Listing all tenant subscriptions requires a platform-scoped administrator context."
            );
        }

        var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        var subscriptions = (await _subscriptionRepo.GetAllSubscriptionsAsync(ct))
            .Where(s =>
                s.Edition?.Scope != EditionScope.Internal && !internalIds.Contains(s.TenantId)
            )
            .ToList();

        // Batch-resolve tenant names to avoid N+1
        var tenantIds = subscriptions.Select(s => s.TenantId).Distinct().ToList();
        var tenantInfoMap = await _tenantInfoResolver.GetByIdsAsync(tenantIds, ct);
        var tenantNameMap = tenantInfoMap.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Name);

        var items = subscriptions
            .Select(s => new GlobalSubscriptionItem(
                Id: _idEncryption.Encrypt(s.Id),
                TenantId: _idEncryption.Encrypt(s.TenantId),
                TenantName: tenantNameMap.GetValueOrDefault(s.TenantId, "Unknown"),
                EditionId: _idEncryption.Encrypt(s.EditionId),
                EditionName: s.Edition?.Name ?? "Unknown",
                Type: s.Type.ToString(),
                Status: s.Status.ToString(),
                StartDate: s.StartDate,
                EndDate: s.EndDate,
                ExpiryBehavior: s.ExpiryBehavior.ToString(),
                IsDowngraded: s.DowngradedFromEditionId != null,
                CreatedAt: s.CreatedAt,
                Currency: s.Currency.ToString(),
                TotalAmount: s.TotalAmount,
                TotalAmountUsd: s.TotalAmountUsd,
                ExchangeRateToUsd: s.ExchangeRateToUsd,
                BaseAmount: s.BaseAmount,
                AdjustmentAmount: s.AdjustmentAmount,
                AppliedPromotionName: s.AppliedPromotionName,
                PromotionDiscount: s.PromotionDiscount,
                RefundType: s.RefundType.ToString(),
                RefundAmount: s.RefundAmount > 0 ? s.RefundAmount : null,
                RefundedAt: s.RefundedAt,
                RefundReason: s.RefundReason
            ))
            .ToList();

        return items;
    }
}

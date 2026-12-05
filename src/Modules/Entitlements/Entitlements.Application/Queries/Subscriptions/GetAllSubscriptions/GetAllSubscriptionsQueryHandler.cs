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

        var entries = subscriptions
            .Select(s =>
                (
                    SubId: s.Id,
                    Item: new GlobalSubscriptionItem(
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
                    )
                )
            )
            .ToList();

        return ApplySort(entries, request.SortBy, request.SortDirection)
            .Select(x => x.Item)
            .ToList();
    }

    private static IEnumerable<(Guid SubId, GlobalSubscriptionItem Item)> ApplySort(
        IReadOnlyList<(Guid SubId, GlobalSubscriptionItem Item)> items,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "tenantname" => descending
                ? items
                    .OrderByDescending(x => x.Item.TenantName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId)
                : items
                    .OrderBy(x => x.Item.TenantName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId),
            "editionname" => descending
                ? items
                    .OrderByDescending(x => x.Item.EditionName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId)
                : items
                    .OrderBy(x => x.Item.EditionName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId),
            "status" => descending
                ? items
                    .OrderByDescending(x => x.Item.Status, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId)
                : items
                    .OrderBy(x => x.Item.Status, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId),
            "type" => descending
                ? items
                    .OrderByDescending(x => x.Item.Type, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId)
                : items
                    .OrderBy(x => x.Item.Type, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId),
            "currency" => descending
                ? items
                    .OrderByDescending(x => x.Item.Currency, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId)
                : items
                    .OrderBy(x => x.Item.Currency, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.SubId),
            "totalamount" => descending
                ? items.OrderByDescending(x => x.Item.TotalAmount).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.TotalAmount).ThenBy(x => x.SubId),
            "totalamountusd" => descending
                ? items.OrderByDescending(x => x.Item.TotalAmountUsd).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.TotalAmountUsd).ThenBy(x => x.SubId),
            "baseamount" => descending
                ? items.OrderByDescending(x => x.Item.BaseAmount).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.BaseAmount).ThenBy(x => x.SubId),
            "adjustmentamount" => descending
                ? items.OrderByDescending(x => x.Item.AdjustmentAmount).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.AdjustmentAmount).ThenBy(x => x.SubId),
            "startdate" => descending
                ? items.OrderByDescending(x => x.Item.StartDate).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.StartDate).ThenBy(x => x.SubId),
            "enddate" => descending
                ? items.OrderByDescending(x => x.Item.EndDate).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.EndDate).ThenBy(x => x.SubId),
            "createdat" => descending
                ? items.OrderByDescending(x => x.Item.CreatedAt).ThenBy(x => x.SubId)
                : items.OrderBy(x => x.Item.CreatedAt).ThenBy(x => x.SubId),
            _ => items.OrderByDescending(x => x.Item.CreatedAt).ThenBy(x => x.SubId),
        };
    }
}

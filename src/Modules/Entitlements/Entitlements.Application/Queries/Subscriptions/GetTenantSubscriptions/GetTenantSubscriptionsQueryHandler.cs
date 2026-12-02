using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetTenantSubscriptions;

/// <summary>Handler for GetTenantSubscriptionsQuery.</summary>
/// <summary>
/// Represents the GetTenantSubscriptionsQueryHandler type.
/// </summary>
public sealed class GetTenantSubscriptionsQueryHandler
    : IRequestHandler<GetTenantSubscriptionsQuery, Result<List<SubscriptionListResponse>>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ICurrentUser? _currentUser;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public GetTenantSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ICurrentUser? currentUser = null,
        IPermissionChecker? permissionChecker = null,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<List<SubscriptionListResponse>>> Handle(
        GetTenantSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser is null || !_currentUser.IsAuthenticated)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.");

        if (
            _currentUser.IsMembershipContext
            || (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("subscriptions.view")
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Missing required permission: subscriptions.view."
            );
        }

        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;

        if (
            (
                _currentUser.EffectiveTenantId.HasValue
                && _currentUser.EffectiveTenantId.Value != tenantId
            )
            || (_currentUser.ClaimTenantId.HasValue && _currentUser.ClaimTenantId.Value != tenantId)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to this tenant's subscriptions."
            );
        }

        if (
            _permissionChecker is not null
            && !await _permissionChecker.CanAccessTenantAsync(tenantId, ct)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to this tenant's subscriptions."
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin && _tenantInfoResolver is not null)
        {
            var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
            if (internalIds.Contains(tenantId))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Internal platform tenant subscriptions are restricted."
                );
            }
        }

        var subscriptions = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
        var sorted = ApplySort(subscriptions, request.SortBy, request.SortDirection).ToList();

        return _mapper.Map<List<SubscriptionListResponse>>(sorted);
    }

    private static IEnumerable<Domain.Entities.TenantSubscription> ApplySort(
        IReadOnlyList<Domain.Entities.TenantSubscription> items,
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
            "editionname" => descending
                ? items
                    .OrderByDescending(
                        s => s.Edition?.Name ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    )
                    .ThenBy(s => s.Id)
                : items
                    .OrderBy(s => s.Edition?.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(s => s.Id),
            "status" => descending
                ? items.OrderByDescending(s => s.Status).ThenBy(s => s.Id)
                : items.OrderBy(s => s.Status).ThenBy(s => s.Id),
            "type" => descending
                ? items.OrderByDescending(s => s.Type).ThenBy(s => s.Id)
                : items.OrderBy(s => s.Type).ThenBy(s => s.Id),
            "currency" => descending
                ? items.OrderByDescending(s => s.Currency).ThenBy(s => s.Id)
                : items.OrderBy(s => s.Currency).ThenBy(s => s.Id),
            "totalamount" => descending
                ? items.OrderByDescending(s => s.TotalAmount).ThenBy(s => s.Id)
                : items.OrderBy(s => s.TotalAmount).ThenBy(s => s.Id),
            "totalamountusd" => descending
                ? items.OrderByDescending(s => s.TotalAmountUsd).ThenBy(s => s.Id)
                : items.OrderBy(s => s.TotalAmountUsd).ThenBy(s => s.Id),
            "baseamount" => descending
                ? items.OrderByDescending(s => s.BaseAmount).ThenBy(s => s.Id)
                : items.OrderBy(s => s.BaseAmount).ThenBy(s => s.Id),
            "adjustmentamount" => descending
                ? items.OrderByDescending(s => s.AdjustmentAmount).ThenBy(s => s.Id)
                : items.OrderBy(s => s.AdjustmentAmount).ThenBy(s => s.Id),
            "startdate" => descending
                ? items.OrderByDescending(s => s.StartDate).ThenBy(s => s.Id)
                : items.OrderBy(s => s.StartDate).ThenBy(s => s.Id),
            "enddate" => descending
                ? items.OrderByDescending(s => s.EndDate).ThenBy(s => s.Id)
                : items.OrderBy(s => s.EndDate).ThenBy(s => s.Id),
            "createdat" => descending
                ? items.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id)
                : items.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id),
            _ => items.OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id),
        };
    }
}

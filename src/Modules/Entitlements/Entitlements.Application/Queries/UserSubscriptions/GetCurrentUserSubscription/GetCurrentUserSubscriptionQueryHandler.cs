using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Commands.UserSubscriptions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.UserSubscriptions.GetCurrentUserSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.UserSubscriptions.GetCurrentUserSubscription;

/// <summary>
/// Executes read operations to resolve the <see cref="GetCurrentUserSubscriptionQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCurrentUserSubscriptionQueryHandler
    : IRequestHandler<GetCurrentUserSubscriptionQuery, Result<UserSubscriptionResponse?>>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomerAccountInfoResolver _userInfo;

    public GetCurrentUserSubscriptionQueryHandler(
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        ICurrentUser currentUser,
        ICustomerAccountInfoResolver userInfo
    )
    {
        _subs = subs;
        _enc = enc;
        _currentUser = currentUser;
        _userInfo = userInfo;
    }

    public async Task<Result<UserSubscriptionResponse?>> Handle(
        GetCurrentUserSubscriptionQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var customerAccountId = _currentUser.Id ?? Guid.Empty;
        if (!SubscriptionOwner.Matches(_currentUser, tenantId, customerAccountId))
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Not authenticated.");

        // Try active subscription first (Active, Trial, Free)
        var sub = await _subs.GetActiveForCustomerAccountAsync(customerAccountId, tenantId, ct);

        // Fallback: show PendingPayment subscription if no active one exists
        // This gives the user immediate visibility after checkout while waiting for webhook
        sub ??= await _subs.GetPendingForCustomerAccountAsync(customerAccountId, tenantId, ct);

        if (sub == null)
            return (UserSubscriptionResponse?)null;

        if (sub.TenantId != tenantId || sub.UserId != customerAccountId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Invalid subscription owner.");

        // Resolve the customer account display name only after verifying ownership.
        var userBasicInfo = await _userInfo.GetByIdAsync(sub.UserId, ct);

        return new UserSubscriptionResponse(
            Id: _enc.Encrypt(sub.Id),
            UserId: _enc.Encrypt(sub.UserId),
            UserName: userBasicInfo?.Name,
            UserEmail: userBasicInfo?.Email,
            TenantId: _enc.Encrypt(sub.TenantId),
            TenantPlanId: _enc.Encrypt(sub.TenantPlanId),
            PlanName: sub.TenantPlan?.Name ?? string.Empty,
            Status: sub.Status.ToString(),
            StartedAt: sub.StartedAt,
            ExpiresAt: sub.ExpiresAt,
            CancelledAt: sub.CancelledAt,
            TrialEndsAt: sub.TrialEndsAt,
            IsAutoRenew: sub.IsAutoRenew,
            IsActive: sub.IsActive,
            IsExpiringSoon: sub.IsExpiringSoon,
            DaysRemaining: sub.DaysRemaining,
            ExternalRef: sub.ExternalRef,
            Notes: sub.Notes,
            TenantPlanVersionNumber: sub.TenantPlanVersionNumber,
            PromotionId: sub.PromotionId != null ? _enc.Encrypt(sub.PromotionId.Value) : null,
            PromotionCode: sub.PromotionCode,
            DiscountAmount: sub.DiscountAmount,
            OriginalPrice: sub.OriginalPrice,
            PaymentMethod: sub.PaymentMethod,
            IsSelfService: sub.IsSelfService,
            GracePeriodEndsAt: sub.GracePeriodEndsAt,
            CreatedAt: sub.CreatedAt,
            UpdatedAt: sub.ModifiedAt
        );
    }
}

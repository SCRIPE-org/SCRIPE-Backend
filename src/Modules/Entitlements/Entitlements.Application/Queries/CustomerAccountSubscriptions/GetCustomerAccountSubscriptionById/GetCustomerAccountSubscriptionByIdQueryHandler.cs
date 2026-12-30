using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptionById;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptionById;

/// <summary>
/// Executes read operations to resolve the <see cref="GetCustomerAccountSubscriptionById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCustomerAccountSubscriptionByIdQueryHandler
    : IRequestHandler<GetCustomerAccountSubscriptionByIdQuery, Result<CustomerAccountSubscriptionResponse>>
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;
    private readonly ICustomerAccountInfoResolver _customerAccountInfo;

    public GetCustomerAccountSubscriptionByIdQueryHandler(
        ICustomerAccountSubscriptionRepository subs,
        IIdEncryptionService enc,
        ILocalizer localizer,
        ICustomerAccountInfoResolver customerAccountInfo
    )
    {
        _subs = subs;
        _enc = enc;
        _l = localizer;
        _customerAccountInfo = customerAccountInfo;
    }

    public async Task<Result<CustomerAccountSubscriptionResponse>> Handle(
        GetCustomerAccountSubscriptionByIdQuery request,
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
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var sub = await _subs.GetByIdAsync(id, ["TenantPlan"], ct);
        if (sub == null || sub.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Resolve user display name
        var customerAccountBasicInfo = await _customerAccountInfo.GetByIdAsync(sub.CustomerAccountId, ct);

        return MapToResponse(sub, customerAccountBasicInfo);
    }

    private CustomerAccountSubscriptionResponse MapToResponse(
        CustomerAccountSubscription sub,
        CustomerAccountBasicInfo? customerAccountInfo
    ) =>
        new(
            Id: _enc.Encrypt(sub.Id),
            CustomerAccountId: _enc.Encrypt(sub.CustomerAccountId),
            CustomerAccountName: customerAccountInfo?.Name,
            CustomerAccountEmail: customerAccountInfo?.Email,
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

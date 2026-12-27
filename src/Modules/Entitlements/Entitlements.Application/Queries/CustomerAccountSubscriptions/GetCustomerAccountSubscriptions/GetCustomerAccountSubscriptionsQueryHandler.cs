using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptions;

/// <summary>
/// Executes read operations to resolve the <see cref="GetCustomerAccountSubscriptions"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCustomerAccountSubscriptionsQueryHandler
    : IRequestHandler<GetCustomerAccountSubscriptionsQuery, Result<PagedResult<CustomerAccountSubscriptionListResponse>>>
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ICustomerAccountInfoResolver _customerAccountInfo;

    public GetCustomerAccountSubscriptionsQueryHandler(
        ICustomerAccountSubscriptionRepository subs,
        IIdEncryptionService enc,
        ICustomerAccountInfoResolver customerAccountInfo
    )
    {
        _subs = subs;
        _enc = enc;
        _customerAccountInfo = customerAccountInfo;
    }

    public async Task<Result<PagedResult<CustomerAccountSubscriptionListResponse>>> Handle(
        GetCustomerAccountSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var pageSize = Math.Min(request.PageSize, 100);

        CustomerAccountSubscriptionStatus? statusFilter = null;
        if (
            !string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<CustomerAccountSubscriptionStatus>(request.Status, true, out var parsed)
        )
            statusFilter = parsed;

        Guid? planIdFilter = null;
        if (!string.IsNullOrWhiteSpace(request.PlanId))
        {
            var decryptedPlanId = _enc.TryDecrypt(request.PlanId);
            if (decryptedPlanId is null || decryptedPlanId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid plan ID filter.");
            planIdFilter = decryptedPlanId.Value;
        }

        var (items, total) = await _subs.GetPagedAsync(
            tenantId,
            request.Page,
            pageSize,
            request.Search,
            statusFilter,
            planIdFilter,
            ct
        );

        // Batch-resolve user display names (avoids N+1 queries)
        var customerAccountIds = items.Select(s => s.CustomerAccountId).Distinct();
        var customerAccountInfoMap = await _customerAccountInfo.GetByIdsAsync(customerAccountIds, ct);

        var responses = items
            .Select(s =>
            {
                customerAccountInfoMap.TryGetValue(s.CustomerAccountId, out var customerAccountInfo);
                return new CustomerAccountSubscriptionListResponse(
                    Id: _enc.Encrypt(s.Id),
                    CustomerAccountId: _enc.Encrypt(s.CustomerAccountId),
                    CustomerAccountName: customerAccountInfo?.Name,
                    CustomerAccountEmail: customerAccountInfo?.Email,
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
            })
            .ToList();

        return new PagedResult<CustomerAccountSubscriptionListResponse>(
            responses,
            total,
            request.Page,
            pageSize
        );
    }
}

using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;


namespace Entitlements.Application.Queries;

/// <summary>Handler for GetTenantSubscriptionsQuery.</summary>
public sealed class GetTenantSubscriptionsQueryHandler
    : IQueryHandler<GetTenantSubscriptionsQuery, List<SubscriptionListResponse>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetTenantSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<List<SubscriptionListResponse>>> Handle(
        GetTenantSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");

        var subscriptions = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);

        return _mapper.Map<List<SubscriptionListResponse>>(subscriptions);
    }
}

/// <summary>Handler for GetSubscriptionByIdQuery.</summary>
public sealed class GetSubscriptionByIdQueryHandler
    : IQueryHandler<GetSubscriptionByIdQuery, SubscriptionResponse>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetSubscriptionByIdQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<SubscriptionResponse>> Handle(
        GetSubscriptionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Subscription not found.");

        // Re-fetch with includes to get edition name
        var allForTenant = await _subscriptionRepo.GetAllForTenantAsync(subscription.TenantId, ct);
        var full = allForTenant.FirstOrDefault(s => s.Id == id);

        return _mapper.Map<SubscriptionResponse>(full ?? subscription);
    }
}

/// <summary>Handler for GetAllSubscriptionsQuery — returns all active subscriptions across all tenants.</summary>
public sealed class GetAllSubscriptionsQueryHandler
    : IQueryHandler<GetAllSubscriptionsQuery, List<GlobalSubscriptionItem>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;

    public GetAllSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<GlobalSubscriptionItem>>> Handle(
        GetAllSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        var subscriptions = await _subscriptionRepo.GetAllSubscriptionsAsync(ct);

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

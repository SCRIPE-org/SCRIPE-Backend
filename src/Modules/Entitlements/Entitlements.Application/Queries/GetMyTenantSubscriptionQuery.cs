using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
/// Self-service query: Get the active subscription for the current user's tenant.
/// Used by tenant admins on the "My Subscription" page — returns the Tier 1
/// TenantSubscription (edition-level), not Tier 2 UserSubscription.
/// </summary>
public sealed record GetMyTenantSubscriptionQuery
    : IQuery<SubscriptionResponse?>;

/// <summary>Handler for GetMyTenantSubscriptionQuery.</summary>
public sealed class GetMyTenantSubscriptionQueryHandler
    : IQueryHandler<GetMyTenantSubscriptionQuery, SubscriptionResponse?>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly AstraFlow.Mapper.IMapper _mapper;

    public GetMyTenantSubscriptionQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        AstraFlow.Mapper.IMapper mapper
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<SubscriptionResponse?>> Handle(
        GetMyTenantSubscriptionQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (tenantId is null || tenantId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "No tenant context available.");

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId.Value, ct);
        if (subscription == null)
            return (SubscriptionResponse?)null;

        return _mapper.Map<SubscriptionResponse>(subscription);
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetMyTenantSubscription;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetMyTenantSubscription;

/// <summary>Handler for GetMyTenantSubscriptionQuery.</summary>
/// <summary>
/// Represents the GetMyTenantSubscriptionQueryHandler type.
/// </summary>
public sealed class GetMyTenantSubscriptionQueryHandler
    : IRequestHandler<GetMyTenantSubscriptionQuery, Result<SubscriptionResponse?>>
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

using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionById;

/// <summary>Handler for GetSubscriptionByIdQuery.</summary>
/// <summary>
/// Represents the GetSubscriptionByIdQueryHandler type.
/// </summary>
public sealed class GetSubscriptionByIdQueryHandler
    : IRequestHandler<GetSubscriptionByIdQuery, Result<SubscriptionResponse>>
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
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");
        var id = decryptedId.Value;

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Subscription not found.");

        // Re-fetch with includes to get edition name
        var allForTenant = await _subscriptionRepo.GetAllForTenantAsync(subscription.TenantId, ct);
        var full = allForTenant.FirstOrDefault(s => s.Id == id);

        return _mapper.Map<SubscriptionResponse>(full ?? subscription);
    }
}

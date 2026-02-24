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

    public GetTenantSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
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

        var result = subscriptions
            .Select(s => new SubscriptionListResponse(
                _idEncryption.Encrypt(s.Id),
                _idEncryption.Encrypt(s.TenantId),
                _idEncryption.Encrypt(s.EditionId),
                s.Edition?.Name ?? "Unknown",
                s.Type.ToString(),
                s.Status.ToString(),
                s.StartDate,
                s.CreatedAt
            ))
            .ToList();

        return result;
    }
}

/// <summary>Handler for GetSubscriptionByIdQuery.</summary>
public sealed class GetSubscriptionByIdQueryHandler
    : IQueryHandler<GetSubscriptionByIdQuery, SubscriptionResponse>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetSubscriptionByIdQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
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

        var editionName = full?.Edition?.Name ?? "Unknown";

        return new SubscriptionResponse(
            _idEncryption.Encrypt(subscription.Id),
            _idEncryption.Encrypt(subscription.TenantId),
            _idEncryption.Encrypt(subscription.EditionId),
            editionName,
            subscription.Type.ToString(),
            subscription.Status.ToString(),
            subscription.StartDate,
            subscription.EndDate,
            subscription.CreatedAt,
            subscription.ModifiedAt
        );
    }
}

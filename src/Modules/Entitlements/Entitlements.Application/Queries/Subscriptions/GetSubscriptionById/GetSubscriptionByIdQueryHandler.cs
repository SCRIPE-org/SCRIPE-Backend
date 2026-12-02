using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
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
    private readonly ICurrentUser? _currentUser;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public GetSubscriptionByIdQueryHandler(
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

    public async Task<Result<SubscriptionResponse>> Handle(
        GetSubscriptionByIdQuery request,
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

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");
        var id = decryptedId.Value;

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Subscription not found.");

        if (
            (
                _currentUser.EffectiveTenantId.HasValue
                && _currentUser.EffectiveTenantId.Value != subscription.TenantId
            )
            || (
                _currentUser.ClaimTenantId.HasValue
                && _currentUser.ClaimTenantId.Value != subscription.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to this tenant subscription."
            );
        }

        if (
            _permissionChecker is not null
            && !await _permissionChecker.CanAccessTenantAsync(subscription.TenantId, ct)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to this tenant subscription."
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin && _tenantInfoResolver is not null)
        {
            var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
            if (internalIds.Contains(subscription.TenantId))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Internal platform tenant subscriptions are restricted."
                );
            }
        }

        // Re-fetch with includes to get edition name
        var allForTenant = await _subscriptionRepo.GetAllForTenantAsync(subscription.TenantId, ct);
        var full = allForTenant.FirstOrDefault(s => s.Id == id);

        return _mapper.Map<SubscriptionResponse>(full ?? subscription);
    }
}

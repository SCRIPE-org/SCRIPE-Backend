using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetTenantEffectiveFeatures;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Features.GetTenantEffectiveFeatures;

/// <summary>
/// Resolves a tenant's effective features by layering:
///   Feature catalog → EditionFeature values → TenantFeatureOverrides.
/// </summary>
public sealed class GetTenantEffectiveFeaturesQueryHandler
    : IRequestHandler<GetTenantEffectiveFeaturesQuery, Result<List<TenantEffectiveFeatureResponse>>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IPermissionChecker? _permissionChecker;

    public GetTenantEffectiveFeaturesQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IFeatureOverrideRepository overrideRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IPermissionChecker? permissionChecker = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _overrideRepo = overrideRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<List<TenantEffectiveFeatureResponse>>> Handle(
        GetTenantEffectiveFeaturesQuery request,
        CancellationToken ct
    )
    {
        // ── Resolve target tenant ──
        Guid tenantId;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            tenantId = decryptedTenantId.Value;

            var accessError = await EntitlementsTenantAccessGuard.EnsureCanAccessTenantAsync(
                tenantId,
                _permissionChecker,
                _currentUser,
                ct
            );
            if (accessError is not null)
                return accessError;
        }
        else
        {
            // Use caller's effective tenant
            var effective = _currentUser.EffectiveTenantId;
            if (!effective.HasValue)
                return Error.Forbidden(ErrorCodes.Forbidden, _l["errors.noTenantContext"]);
            tenantId = effective.Value;
        }

        // ── Get active subscription with edition features ──
        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);

        // ── Get all features from catalog ──
        var allFeatures = await _featureRepo.GetAllActiveAsync(ct);

        // ── Build edition feature lookup ──
        var editionFeatures = new Dictionary<Guid, string>();
        if (subscription?.Edition?.Features != null)
        {
            foreach (var ef in subscription.Edition.Features.Where(f => !f.IsDeleted))
            {
                editionFeatures[ef.FeatureId] = ef.Value;
            }
        }

        // ── Get overrides for this tenant ──
        var overrides = await _overrideRepo.GetByTenantAsync(tenantId, ct);
        var overrideLookup = overrides
            .Where(o => !o.IsDeleted)
            .ToDictionary(o => o.FeatureId, o => o.Value);

        // ── Build effective features list ──
        var result = new List<TenantEffectiveFeatureResponse>();

        foreach (var feature in allFeatures)
        {
            var editionValue = editionFeatures.TryGetValue(feature.Id, out var ev)
                ? ev
                : feature.DefaultValue;

            var hasOverride = overrideLookup.TryGetValue(feature.Id, out var overrideValue);

            var effectiveValue = hasOverride ? overrideValue! : editionValue;

            result.Add(
                new TenantEffectiveFeatureResponse(
                    FeatureId: _idEncryption.Encrypt(feature.Id),
                    Name: feature.Name,
                    DisplayNameEn: feature.DisplayNameEn,
                    DisplayNameAr: feature.DisplayNameAr,
                    ValueType: feature.ValueType.ToString(),
                    EditionValue: editionValue,
                    OverrideValue: hasOverride ? overrideValue : null,
                    EffectiveValue: effectiveValue,
                    Category: feature.Category,
                    Module: feature.Module,
                    HasOverride: hasOverride
                )
            );
        }

        // Sort by category then by sort order
        result = result.OrderBy(f => f.Category).ThenBy(f => f.Name).ToList();

        return result;
    }
}

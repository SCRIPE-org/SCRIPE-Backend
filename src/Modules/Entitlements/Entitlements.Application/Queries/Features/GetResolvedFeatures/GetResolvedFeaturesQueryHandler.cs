using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetResolvedFeatures;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Features.GetResolvedFeatures;

/// <summary>
/// Handler for GetResolvedFeaturesQuery — returns all features with their effective values
/// for a given tenant, showing the resolution source (Default, Edition, or Override).
/// </summary>
public sealed class GetResolvedFeaturesQueryHandler
    : IRequestHandler<GetResolvedFeaturesQuery, Result<List<ResolvedFeatureDto>>>
{
    private readonly IFeatureRepository _featureRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetResolvedFeaturesQueryHandler(
        IFeatureRepository featureRepo,
        ISubscriptionRepository subscriptionRepo,
        IFeatureOverrideRepository overrideRepo,
        IIdEncryptionService idEncryption
    )
    {
        _featureRepo = featureRepo;
        _subscriptionRepo = subscriptionRepo;
        _overrideRepo = overrideRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<ResolvedFeatureDto>>> Handle(
        GetResolvedFeaturesQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;

        // Load all features
        var allFeatures = await _featureRepo.GetAllAsync(ct);
        var activeFeatures = allFeatures.Where(f => !f.IsDeleted).ToList();

        // Load tenant's overrides
        var overrides = await _overrideRepo.GetByTenantAsync(tenantId, ct);
        var overrideMap = overrides.ToDictionary(o => o.FeatureId, o => o);

        // Load tenant's active subscriptions (to get edition feature values)
        var subscriptions = await _subscriptionRepo.GetActiveForTenantAsync(tenantId, ct);

        // Build edition feature map (merge: take the best/highest value from all active subs)
        var editionFeatureMap = new Dictionary<Guid, string>();
        foreach (var sub in subscriptions)
        {
            if (sub.Edition?.Features == null)
                continue;

            foreach (var ef in sub.Edition.Features.Where(f => !f.IsDeleted))
            {
                if (!editionFeatureMap.ContainsKey(ef.FeatureId))
                {
                    editionFeatureMap[ef.FeatureId] = ef.Value;
                }
                else
                {
                    // Merge: take the best value
                    var feature = activeFeatures.FirstOrDefault(f => f.Id == ef.FeatureId);
                    if (feature != null)
                    {
                        editionFeatureMap[ef.FeatureId] = MergeValues(
                            editionFeatureMap[ef.FeatureId],
                            ef.Value,
                            feature.ValueType
                        );
                    }
                }
            }
        }

        // Resolve each feature using the chain: Override → Edition → Default
        var result = activeFeatures
            .Select(f =>
            {
                string effectiveValue;
                string source;

                if (overrideMap.TryGetValue(f.Id, out var ov) && !ov.IsDeleted)
                {
                    effectiveValue = ov.Value;
                    source = "Override";
                }
                else if (editionFeatureMap.TryGetValue(f.Id, out var edVal))
                {
                    effectiveValue = edVal;
                    source = "Edition";
                }
                else
                {
                    effectiveValue = f.DefaultValue;
                    source = "Default";
                }

                return new ResolvedFeatureDto(
                    _idEncryption.Encrypt(f.Id),
                    f.Name,
                    f.DisplayNameEn ?? f.Name,
                    f.DisplayNameAr ?? f.DisplayNameEn ?? f.Name,
                    f.ValueType.ToString(),
                    effectiveValue,
                    source
                );
            })
            .ToList();

        return result;
    }

    /// <summary>Merge two feature values using "take the best" strategy.</summary>
    private static string MergeValues(
        string existingValue,
        string newValue,
        FeatureValueType valueType
    )
    {
        return valueType switch
        {
            // Boolean: OR — if either is true, result is true
            FeatureValueType.Boolean => (existingValue == "true" || newValue == "true")
                ? "true"
                : "false",

            // Numeric: MAX — take the higher value (-1 = unlimited = always wins)
            FeatureValueType.Numeric => MergeNumeric(existingValue, newValue),

            // String: last one wins (for now)
            _ => newValue,
        };
    }

    private static string MergeNumeric(string a, string b)
    {
        if (!int.TryParse(a, out var intA))
            intA = 0;
        if (!int.TryParse(b, out var intB))
            intB = 0;

        // -1 = unlimited, always wins
        if (intA == -1 || intB == -1)
            return "-1";

        return Math.Max(intA, intB).ToString();
    }
}

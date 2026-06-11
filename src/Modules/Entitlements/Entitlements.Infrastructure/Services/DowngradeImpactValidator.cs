using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;

using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Compares a tenant's current resource counts against the target edition's
/// feature limits to produce a downgrade impact report.
///
/// Uses the same feature names as TenantQuotaService for consistency:
///   - Identity.Admins.MaxPerTenant
///   - Identity.Roles.MaxPerTenant
///   - Tenancy.MaxDirectChildren
///   - Identity.UserGroups.MaxPerTenant
/// </summary>
public sealed class DowngradeImpactValidator : IDowngradeImpactValidator
{
    private readonly IEditionRepository _editionRepo;
    private readonly ITenantResourceCountProvider _resourceCountProvider;
    private readonly ILogger<DowngradeImpactValidator> _logger;

    // Maps feature names → resource entity name keys (matching TenantQuotaService)
    private static readonly (string FeatureName, string ResourceType)[] QuotaFeatures =
    [
        ("Identity.Admins.MaxPerTenant", "admin"),
        ("Identity.Roles.MaxPerTenant", "role"),
        ("Tenancy.MaxDirectChildren", "subTenant"),
        ("Identity.UserGroups.MaxPerTenant", "userGroup"),
    ];

    public DowngradeImpactValidator(
        IEditionRepository editionRepo,
        ITenantResourceCountProvider resourceCountProvider,
        ILogger<DowngradeImpactValidator> logger
    )
    {
        _editionRepo = editionRepo;
        _resourceCountProvider = resourceCountProvider;
        _logger = logger;
    }

    public async Task<DowngradeImpactReport> ValidateAsync(
        Guid tenantId,
        Guid targetEditionId,
        CancellationToken ct = default
    )
    {
        var overflows = new List<ResourceOverflow>();

        // Load target edition with all feature values
        var edition = await _editionRepo.GetWithFeaturesAsync(targetEditionId, ct);
        if (edition == null)
        {
            _logger.LogWarning(
                "DowngradeImpactValidator: target edition {EditionId} not found, returning no overflow",
                targetEditionId
            );
            return new DowngradeImpactReport(false, overflows);
        }

        // Build a lookup: featureName → value string
        var featureValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ef in edition.Features)
        {
            if (ef.Feature?.Name != null)
                featureValues[ef.Feature.Name] = ef.Value;
        }

        // Get current resource counts
        var counts = new Dictionary<string, int>
        {
            ["admin"] = await _resourceCountProvider.GetAdminCountAsync(tenantId, ct),
            ["role"] = await _resourceCountProvider.GetRoleCountAsync(tenantId, ct),
            ["subTenant"] = await _resourceCountProvider.GetSubTenantCountAsync(tenantId, ct),
            ["userGroup"] = await _resourceCountProvider.GetUserGroupCountAsync(tenantId, ct),
        };

        // Compare each quota feature
        foreach (var (featureName, resourceType) in QuotaFeatures)
        {
            var newLimit = ParseLimit(featureValues, featureName);

            // -1 = unlimited → no overflow possible
            if (newLimit == -1)
                continue;

            var currentCount = counts.GetValueOrDefault(resourceType, 0);
            if (currentCount > newLimit)
            {
                overflows.Add(
                    new ResourceOverflow(
                        ResourceType: resourceType,
                        FeatureName: featureName,
                        CurrentCount: currentCount,
                        NewLimit: newLimit,
                        OverflowCount: currentCount - newLimit
                    )
                );
            }
        }

        return new DowngradeImpactReport(overflows.Count > 0, overflows);
    }

    /// <summary>
    /// Parse a numeric limit from the edition feature values.
    /// Returns -1 (unlimited) if the feature is not found or cannot be parsed.
    /// "0" is treated as 0 (no resources allowed), not unlimited.
    /// </summary>
    private static int ParseLimit(Dictionary<string, string> featureValues, string featureName)
    {
        if (!featureValues.TryGetValue(featureName, out var value))
            return -1; // Feature not in edition → unlimited (fail-open)

        if (int.TryParse(value, out var limit))
            return limit;

        return -1; // Unparseable → unlimited (fail-open)
    }
}

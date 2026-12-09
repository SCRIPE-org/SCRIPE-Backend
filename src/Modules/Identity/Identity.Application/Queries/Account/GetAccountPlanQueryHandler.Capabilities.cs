using Identity.Application.DTOs.Account;
using Identity.Application.Services;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Effective three-state module capability computation driven by real edition features for
/// <see cref="GetAccountPlanQueryHandler"/>.
/// </summary>
public sealed partial class GetAccountPlanQueryHandler
{
    private async Task<IReadOnlyList<AccountModuleCapabilityDto>> BuildThreeStateCapabilitiesAsync(
        bool isPlatformSovereign,
        bool isSuperAdmin,
        Guid? tenantId,
        IReadOnlyList<string> permissions,
        CancellationToken ct
    )
    {
        bool HasPermAnyPrefix(string[] prefixes) =>
            isPlatformSovereign
            || isSuperAdmin
            || prefixes.Any(prefix =>
                permissions.Any(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            );

        static string ResolveState(bool featureEnabled, bool hasPermission) =>
            !featureEnabled ? "LockedUpgradeRequired"
            : hasPermission ? "AllowedAndActive"
            : "OrgOwnsRequestRole";

        var integrationsEnabled =
            isPlatformSovereign
            || await AccountFeatureGateEvaluator.IsIntegrationsApiKeysEnabledAsync(
                _featureChecker,
                tenantId,
                ct
            );

        var capabilities = new List<AccountModuleCapabilityDto>
        {
            new(
                "Identity.ZeroTrustSso",
                "Identity",
                "Sovereign Identity, Security Posture & RBAC",
                "Zero-Trust Security",
                "AllowedAndActive",
                null,
                "admins.read"
            ),
            new(
                "Integrations.ApiKeys",
                "Integrations",
                "Personal Access Tokens, Webhooks & Automation Scopes",
                "Developer Integrations",
                ResolveState(integrationsEnabled, HasPermAnyPrefix(["integrations", "apikeys"])),
                integrationsEnabled ? null : "SCRIPE Professional Operations Edition",
                "integrations.read"
            ),
        };

        foreach (var spec in ModularCapabilitySpecs)
        {
            var featureEnabled = false;
            foreach (var flag in spec.RequiredAnyFeatures)
            {
                if (await IsModuleFeatureEnabledAsync(tenantId, isPlatformSovereign, flag, ct))
                {
                    featureEnabled = true;
                    break;
                }
            }

            capabilities.Add(
                new AccountModuleCapabilityDto(
                    spec.Key,
                    spec.ModuleName,
                    spec.Description,
                    spec.Category,
                    ResolveState(featureEnabled, HasPermAnyPrefix(spec.PermissionPrefixes)),
                    featureEnabled ? null : spec.UpgradeEditionHint,
                    spec.RequiredPermissionCode
                )
            );
        }

        // Omit unshipped modules (FootballIntelligence) unless explicitly enabled for the tenant.
        if (
            !isPlatformSovereign
            && _featureChecker is not null
            && tenantId is Guid tid
            && tid != Guid.Empty
            && await _featureChecker.IsEnabledAsync(tid, "FootballIntelligence.Enabled", ct)
        )
        {
            capabilities.Add(
                new AccountModuleCapabilityDto(
                    "FootballIntelligence.TacticsEngine",
                    "FootballIntelligence",
                    "Match Tactics, Pitch Builder & Position Trials",
                    "Football Intelligence",
                    HasPermAnyPrefix(["football"]) ? "AllowedAndActive" : "OrgOwnsRequestRole",
                    null,
                    "football.tactics.read"
                )
            );
        }

        return capabilities;
    }
}

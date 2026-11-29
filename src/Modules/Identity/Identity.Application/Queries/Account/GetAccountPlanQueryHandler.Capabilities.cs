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
        bool HasPermPrefix(string prefix) =>
            isPlatformSovereign
            || isSuperAdmin
            || permissions.Any(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        static string ResolveState(bool featureEnabled, bool hasPermission)
        {
            if (!featureEnabled)
                return "LockedUpgradeRequired";

            return hasPermission ? "AllowedAndActive" : "OrgOwnsRequestRole";
        }

        var integrationsEnabled =
            isPlatformSovereign
            || await AccountFeatureGateEvaluator.IsIntegrationsApiKeysEnabledAsync(
                _featureChecker,
                tenantId,
                ct
            );
        var venueEnabled = await IsModuleFeatureEnabledAsync(
            tenantId,
            isPlatformSovereign,
            "Venue.Enabled",
            ct
        );
        var crmEnabled = await IsModuleFeatureEnabledAsync(
            tenantId,
            isPlatformSovereign,
            "CRM.Enabled",
            ct
        );
        var analyticsEnabled = await IsModuleFeatureEnabledAsync(
            tenantId,
            isPlatformSovereign,
            "Analytics.Enabled",
            ct
        );
        var complianceEnabled = await IsModuleFeatureEnabledAsync(
            tenantId,
            isPlatformSovereign,
            "Compliance.Enabled",
            ct
        );
        var dataTransferEnabled =
            await IsModuleFeatureEnabledAsync(
                tenantId,
                isPlatformSovereign,
                "DataTransfer.Access",
                ct
            )
            || await IsModuleFeatureEnabledAsync(
                tenantId,
                isPlatformSovereign,
                "DataTransfer.Enabled",
                ct
            );
        var customFieldsEnabled = await IsModuleFeatureEnabledAsync(
            tenantId,
            isPlatformSovereign,
            "CustomFields.Enabled",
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
                ResolveState(
                    integrationsEnabled,
                    HasPermPrefix("integrations") || HasPermPrefix("apikeys")
                ),
                integrationsEnabled ? null : "SCRIPE Professional Operations Edition",
                "integrations.read"
            ),
            new(
                "Venue.ResourceEngine",
                "Venue",
                "Multi-Branch Facility Topology & Conflict Scheduling",
                "Venue Operations",
                ResolveState(
                    venueEnabled,
                    HasPermPrefix("venue")
                        || HasPermPrefix("booking")
                        || HasPermPrefix("facilities")
                        || HasPermPrefix("reservations")
                ),
                venueEnabled ? null : "SCRIPE Venue Operations Add-On",
                "venue.bookings.read"
            ),
            new(
                "CRM.CommercialPipeline",
                "CRM",
                "B2B Commercial Leads, Accounts & Deal Pipelines",
                "Revenue Operations",
                ResolveState(crmEnabled, HasPermPrefix("crm") || HasPermPrefix("lead")),
                crmEnabled ? null : "SCRIPE Commercial CRM Edition",
                "crm.pipelines.read"
            ),
            new(
                "Analytics.OperationsIntelligence",
                "Analytics",
                "Operational Telemetry, Dashboards & Executive Insights",
                "Analytics & BI",
                ResolveState(analyticsEnabled, HasPermPrefix("analytics")),
                analyticsEnabled ? null : "SCRIPE Professional Operations Edition",
                "analytics.read"
            ),
            new(
                "Compliance.GovernanceSuite",
                "Compliance",
                "Consent Management, DSR Workflows & Audit Retention",
                "Governance & Privacy",
                ResolveState(
                    complianceEnabled,
                    HasPermPrefix("compliance") || HasPermPrefix("gdpr") || HasPermPrefix("audit")
                ),
                complianceEnabled ? null : "SCRIPE Professional Operations Edition",
                "compliance.read"
            ),
            new(
                "DataTransfer.PortabilityEngine",
                "DataTransfer",
                "Structured Multi-Entity Data Import & Export Pipelines",
                "Data Portability",
                ResolveState(
                    dataTransferEnabled,
                    HasPermPrefix("datatransfer")
                        || HasPermPrefix("import")
                        || HasPermPrefix("export")
                ),
                dataTransferEnabled ? null : "SCRIPE Professional Operations Edition",
                "datatransfer.export"
            ),
            new(
                "CustomFields.SchemaEngine",
                "CustomFields",
                "Dynamic Entity Schema Extension & Custom Attributes",
                "Platform Extensibility",
                ResolveState(customFieldsEnabled, HasPermPrefix("customfields")),
                customFieldsEnabled ? null : "SCRIPE Professional Operations Edition",
                "customfields.read"
            ),
        };

        // Omit unshipped modules (Academy, FootballIntelligence) unless explicitly enabled for the tenant.
        if (
            !isPlatformSovereign
            && _featureChecker is not null
            && tenantId is Guid tid
            && tid != Guid.Empty
        )
        {
            if (await _featureChecker.IsEnabledAsync(tid, "Academy.Enabled", ct))
            {
                capabilities.Add(
                    new(
                        "Academy.EnrollmentEngine",
                        "Academy",
                        "Multi-Sport Term Schedules & Roster Administration",
                        "Academy Operations",
                        HasPermPrefix("academy") ? "AllowedAndActive" : "OrgOwnsRequestRole",
                        null,
                        "academy.programs.read"
                    )
                );
            }

            if (await _featureChecker.IsEnabledAsync(tid, "FootballIntelligence.Enabled", ct))
            {
                capabilities.Add(
                    new(
                        "FootballIntelligence.TacticsEngine",
                        "FootballIntelligence",
                        "Match Tactics, Pitch Builder & Position Trials",
                        "Football Intelligence",
                        HasPermPrefix("football") ? "AllowedAndActive" : "OrgOwnsRequestRole",
                        null,
                        "football.tactics.read"
                    )
                );
            }
        }

        return capabilities;
    }
}

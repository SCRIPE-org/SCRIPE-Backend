namespace Identity.Application.Services;

internal static partial class AccountFeatureGateEvaluator
{
    private sealed record ModuleFeatureRule(
        string[] Modules,
        string[] CodePrefixes,
        string[] RequiredAnyFeatures
    );

    private static readonly ModuleFeatureRule[] ModuleFeatureRules =
    [
        new(["CRM"], ["crm.", "provider.sales."], ["CRM.Enabled"]),
        new(
            ["Venue", "FacilityOperations", "ResourceSchedulingBooking"],
            [
                "venue.",
                "venue-",
                "booking",
                "facilities.",
                "facility-resource-profiles.",
                "reservations.",
                "availability-",
                "blackouts.",
                "maintenance-blocks.",
                "schedulable-resources.",
            ],
            ["Venue.Enabled"]
        ),
        new(["Analytics"], ["analytics.", "analytics-events."], ["Analytics.Enabled"]),
        new(["Compliance"], ["compliance.", "compliance_"], ["Compliance.Enabled"]),
        new(["DataTransfer"], ["datatransfer."], ["DataTransfer.Access", "DataTransfer.Enabled"]),
        new(["CustomFields"], ["customfields.", "custom-field"], ["CustomFields.Enabled"]),
        new(["Integrations"], ["integrations.", "apikeys.", "webhooks."], ["Integrations.Enabled"]),
        new(["Academy"], ["academy.", "academy-"], ["Academy.Enabled"]),
        new(["FootballIntelligence"], ["football"], ["FootballIntelligence.Enabled"]),
        new(
            ["CatalogPricing"],
            ["catalog-pricing.", "catalogpricing."],
            ["CatalogPricing.Enabled"]
        ),
        new(["Finance"], ["finance."], ["Finance.Enabled"]),
        new(["SportsCore"], ["sports-core.", "sportscore."], ["SportsCore.Enabled"]),
        new(
            ["Hrms"],
            [
                "hrms.",
                "hrms-",
                "attendance-",
                "candidates.",
                "certifications.",
                "compensation",
                "daily-wages.",
                "employee-advances.",
                "employee-custody.",
                "employee-documents.",
                "employee-penalties.",
                "employment-",
                "end-of-service.",
                "interviews.",
                "job-",
                "leave-",
                "payroll.",
                "payroll-bank-files.",
                "personal-records.",
                "project-cost-allocations.",
                "public-holidays.",
                "qualifications.",
                "schedule-assignments.",
                "shift-",
                "staff-",
                "statutory-compliance.",
                "work-schedules.",
            ],
            ["Hrms.Enabled"]
        ),
        new(
            ["OrganizationCore"],
            [
                "organization.",
                "organization-core.",
                "org.",
                "branches.",
                "business-units.",
                "departments.",
                "legal-entities.",
                "sites.",
                "teams.",
            ],
            ["OrganizationCore.Enabled"]
        ),
        new(
            ["Contacts"],
            ["contacts", "contacts.", "person-profiles.", "organization-profiles.", "contact-roles.", "contact-relationships.", "contact-points.", "merge-candidates."],
            ["Contacts.Enabled"]
        ),
        new(["WorkManagement"], ["work-items.", "workmanagement."], ["WorkManagement.Enabled"]),
        new(["Media", "Media Management"], ["media.", "medias."], ["Media.Enabled"]),
        new(
            ["Communication", "Notification Management", "Message Templates", "Manual Emails"],
            [
                "communication.",
                "emails.",
                "notifications.",
                "email-templates.",
                "manual-emails.",
                "message-templates.",
            ],
            ["Communication.Enabled"]
        ),
        new(["Plugins"], ["plugins.", "plugins_"], ["Plugins.Enabled"]),
        new(
            ["Marketplace"],
            [
                "marketplace.",
                "marketplace_",
                "applistings.",
                "appsubmissions.",
                "developerprofiles.",
                "appreviews.",
                "apppurchases.",
                "developerpayouts.",
                "marketplacesettings.",
            ],
            ["Marketplace.Enabled"]
        ),
    ];

    private static readonly string[] EntitlementsModules =
    [
        "Entitlements",
        "Subscription",
        "Billing",
    ];

    private static readonly string[] EntitlementsPrefixes =
    [
        "entitlements.",
        "tenant_plans.",
        "tenant_plan_promotions.",
        "tenant_feature_definitions.",
        "customer_account_subscriptions.",
        "tenant_stripe_connect.",
        "tenant_payment_gateways.",
        "features.",
        "editions.",
        "bundles.",
        "subscriptions.",
        "invoices.",
        "transactions.",
        "billing.",
        "payment_gateways.",
        "stripe_connect.",
        "commissions.",
        "revenue_analytics.",
        "platform_stripe.",
        "onboarding_",
        "signup_content.",
    ];

    private static readonly string[] IdentityCoreModules =
    [
        "Identity",
        "Tenancy",
        "User Management",
        "Customer Account Management",
        "Role Management",
        "User Group Management",
        "Tenant Management",
        "Tenant Settings",
        "Permission Management",
        "Security Management",
        "Security Monitoring",
        "Audit Management",
        "Recycle Bin",
        "SSO & Identity",
        "Menu Management",
        "Dashboard",
        "Customization",
        "System Management",
        "Observability",
        "Identity Context",
    ];

    private static readonly string[] IdentityCorePrefixes =
    [
        "users.",
        "customer-accounts.",
        "roles.",
        "user_groups.",
        "user-groups.",
        "tenants.",
        "sub_tenants.",
        "tenant_settings.",
        "tenant-settings.",
        "tenant_security_policy.",
        "tenant-security-policy.",
        "identity.",
        "identity_context.",
        "identity_providers.",
        "identity-providers.",
        "oauth_apps.",
        "oauth.",
        "permissions.",
        "security.",
        "audit.",
        "recycle_bin.",
        "recycle-bin.",
        "menus.",
        "dashboard.",
        "themes.",
        "customization.",
        "branding.",
        "system_settings.",
        "profile.",
        "observability.",
        "system.",
    ];

    private static bool MatchesModuleOrPrefix(
        string code,
        string? moduleKey,
        string[] modules,
        string[] prefixes
    )
    {
        if (!string.IsNullOrEmpty(moduleKey))
        {
            foreach (var m in modules)
            {
                if (string.Equals(moduleKey, m, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return HasAnyPrefix(code, prefixes);
    }

    private static bool HasAnyPrefix(string code, params string[] prefixes)
    {
        foreach (var prefix in prefixes)
        {
            if (code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string ResolveEntitlementsFeatureFlag(string code)
    {
        if (
            HasAnyPrefix(
                code,
                "tenant_plans.",
                "tenant_plan_promotions.",
                "tenant_feature_definitions."
            )
        )
            return "Entitlements.TenantPlans.Enabled";

        if (HasAnyPrefix(code, "customer_account_subscriptions."))
            return "Entitlements.CustomerAccountSubscriptions.Enabled";

        if (HasAnyPrefix(code, "tenant_stripe_connect."))
            return "Entitlements.TenantStripeConnect.Enabled";

        if (HasAnyPrefix(code, "tenant_payment_gateways."))
            return "Entitlements.TenantGateways.Enabled";

        if (HasAnyPrefix(code, "billing.", "invoices.", "transactions."))
            return "Entitlements.Billing.Enabled";

        if (HasAnyPrefix(code, "revenue_analytics."))
            return "Entitlements.Analytics.Enabled";

        return "Entitlements.Enabled";
    }
}

namespace Identity.Application.Queries.Account;

public sealed partial class GetAccountPlanQueryHandler
{
    private sealed record ModularCapabilitySpec(
        string Key,
        string ModuleName,
        string Description,
        string Category,
        string[] RequiredAnyFeatures,
        string[] PermissionPrefixes,
        string UpgradeEditionHint,
        string RequiredPermissionCode
    );

    private static readonly ModularCapabilitySpec[] ModularCapabilitySpecs =
    [
        new(
            "Venue.ResourceEngine",
            "Venue",
            "Multi-Branch Facility Topology & Conflict Scheduling",
            "Venue Operations",
            ["Venue.Enabled"],
            ["venue", "booking", "facilities", "reservations"],
            "SCRIPE Venue Operations Add-On",
            "venue.bookings.read"
        ),
        new(
            "CRM.CommercialPipeline",
            "CRM",
            "B2B Commercial Leads, Accounts & Deal Pipelines",
            "Revenue Operations",
            ["CRM.Enabled"],
            ["crm", "lead"],
            "SCRIPE Commercial CRM Edition",
            "crm.pipelines.read"
        ),
        new(
            "Analytics.OperationsIntelligence",
            "Analytics",
            "Operational Telemetry, Dashboards & Executive Insights",
            "Analytics & BI",
            ["Analytics.Enabled"],
            ["analytics"],
            "SCRIPE Professional Operations Edition",
            "analytics.read"
        ),
        new(
            "Compliance.GovernanceSuite",
            "Compliance",
            "Consent Management, DSR Workflows & Audit Retention",
            "Governance & Privacy",
            ["Compliance.Enabled"],
            ["compliance", "gdpr", "audit"],
            "SCRIPE Professional Operations Edition",
            "compliance.read"
        ),
        new(
            "DataTransfer.PortabilityEngine",
            "DataTransfer",
            "Structured Multi-Entity Data Import & Export Pipelines",
            "Data Portability",
            ["DataTransfer.Access", "DataTransfer.Enabled"],
            ["datatransfer", "import", "export"],
            "SCRIPE Professional Operations Edition",
            "datatransfer.export"
        ),
        new(
            "CustomFields.SchemaEngine",
            "CustomFields",
            "Dynamic Entity Schema Extension & Custom Attributes",
            "Platform Extensibility",
            ["CustomFields.Enabled"],
            ["customfields"],
            "SCRIPE Professional Operations Edition",
            "customfields.read"
        ),
        new(
            "Academy.EnrollmentEngine",
            "Academy",
            "Multi-Sport Term Schedules & Roster Administration",
            "Academy Operations",
            ["Academy.Enabled"],
            ["academy"],
            "SCRIPE Sports Pro Edition",
            "academy-programs.view"
        ),
        new(
            "OrganizationCore.HierarchyEngine",
            "OrganizationCore",
            "Legal Entities, Business Units, Branches, Sites & Departments",
            "Organization Structure",
            ["OrganizationCore.Enabled"],
            ["branches", "business-units", "departments", "legal-entities", "sites", "teams"],
            "SCRIPE Enterprise Core",
            "branches.view"
        ),
        new(
            "Contacts.MasterDirectory",
            "Contacts",
            "Shared Customer, Partner & Contact Directory",
            "Master Contacts Directory",
            ["Contacts.Enabled"],
            [
                "contacts",
                "person-profiles",
                "organization-profiles",
                "contact-roles",
                "contact-relationships",
                "contact-points",
            ],
            "SCRIPE Enterprise Core",
            "contacts.view"
        ),
        new(
            "Hrms.WorkforceSuite",
            "Hrms",
            "Staff Profiles, Attendance, Shifts, Leave & Payroll Operations",
            "Human Resources",
            ["Hrms.Enabled"],
            ["hrms", "staff-", "payroll", "attendance-"],
            "SCRIPE Enterprise Core",
            "staff-members.view"
        ),
        new(
            "WorkManagement.ExecutionEngine",
            "WorkManagement",
            "Cross-Functional Tasks, Checklists & Operational Work Items",
            "Work Management",
            ["WorkManagement.Enabled"],
            ["work-items", "workmanagement"],
            "SCRIPE Enterprise Core",
            "work-items.view"
        ),
        new(
            "Communication.OmnichannelHub",
            "Communication",
            "Email Templates, Notifications & Multi-Channel Messaging",
            "Communications",
            ["Communication.Enabled"],
            ["notifications", "email-templates", "manual-emails"],
            "SCRIPE Enterprise Core",
            "notifications.view"
        ),
        new(
            "Media.AssetVault",
            "Media",
            "Tenant Media Library, Optimized Storage & Signed Delivery",
            "Media Library",
            ["Media.Enabled"],
            ["media"],
            "SCRIPE Enterprise Core",
            "medias.view"
        ),
        new(
            "CatalogPricing.CommercialEngine",
            "CatalogPricing",
            "Reusable Product Catalogs, Price Books, Rules & Quote Calculations",
            "Catalog & Pricing",
            ["CatalogPricing.Enabled"],
            ["catalog-pricing"],
            "SCRIPE Enterprise Commerce",
            "catalog-pricing.view-commercials.execute"
        ),
        new(
            "Finance.BillingLedger",
            "Finance",
            "Customer Invoices, Receivables, Payments & Multi-Gateway Settlement",
            "Finance & Billing",
            ["Finance.Enabled"],
            ["finance"],
            "SCRIPE Enterprise Commerce",
            "finance.receivables.view"
        ),
        new(
            "SportsCore.TaxonomyEngine",
            "SportsCore",
            "Sports Disciplines, Competition Levels & Athletic Taxonomy",
            "Sports Core",
            ["SportsCore.Enabled"],
            ["sports-core"],
            "SCRIPE Club Pro",
            "sports-core.sports.view"
        ),
    ];
}

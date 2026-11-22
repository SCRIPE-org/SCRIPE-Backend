using Core.Application.Abstractions.Seeding;

namespace Compliance.Infrastructure.Providers;

/// <summary>
/// Compliance module feature provider.
///
/// Declares all feature definitions that control what GDPR/CCPA/HIPAA compliance
/// capabilities a tenant can access based on their subscription edition.
///
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// Registered as Singleton in Compliance.Infrastructure DependencyInjection.cs.
///
/// FeatureDefinition(Key, NameEn, NameAr, DescriptionEn?, DescriptionAr?, ValueType, DefaultValue, Category, SortOrder)
/// </summary>
public sealed class ComplianceFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Compliance";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  COMPLIANCE MODULE — GDPR / CCPA / HIPAA Data Governance
            // ═══════════════════════════════════════════════════════════════
            new(
                "Compliance.Enabled",
                "Compliance Module",
                "وحدة الامتثال",
                "Enable the Compliance module — GDPR/CCPA/HIPAA data governance center",
                null,
                "Boolean",
                "false",
                "Modules",
                700
            ),
            new(
                "Compliance.DataSubjectRequests.Enabled",
                "Data Subject Requests",
                "طلبات موضوع البيانات",
                "Enable GDPR/privacy data subject request (DSR) processing",
                null,
                "Boolean",
                "false",
                "Modules",
                701
            ),
            new(
                "Compliance.DataRetention.Enabled",
                "Data Retention Policies",
                "سياسات الاحتفاظ بالبيانات",
                "Enable configuring and enforcing data retention policies",
                null,
                "Boolean",
                "false",
                "Modules",
                702
            ),
            new(
                "Compliance.ConsentManagement.Enabled",
                "Consent Management",
                "إدارة الموافقة",
                "Enable tracking and managing user consent records",
                null,
                "Boolean",
                "false",
                "Modules",
                703
            ),
            new(
                "Compliance.AuditTrail.Enabled",
                "Compliance Audit Trail",
                "مسار التدقيق للامتثال",
                "Enable compliance-grade immutable audit trail",
                null,
                "Boolean",
                "false",
                "Modules",
                704
            ),
            new(
                "Compliance.Dsr.Enabled",
                "Data Subject Requests (DSR)",
                "طلبات أصحاب البيانات",
                "Enable DSR management — GDPR right-to-access, erasure, portability",
                null,
                "Boolean",
                "false",
                "Modules",
                710
            ),
            new(
                "Compliance.Dsr.MaxActivePerTenant",
                "Max Active DSRs",
                "الحد الأقصى لطلبات DSR النشطة",
                "Maximum concurrent active DSRs per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                711
            ),
            new(
                "Compliance.Dsr.SlaHours",
                "DSR SLA Hours",
                "ساعات معيار مستوى خدمة DSR",
                "SLA window in hours for DSR completion (default 720h = 30 days per GDPR Art. 12)",
                null,
                "Numeric",
                "720",
                "Configuration",
                712
            ),
            new(
                "Compliance.Retention.Enabled",
                "Data Retention",
                "الاحتفاظ بالبيانات",
                "Enable data retention policy management — auto-anonymize or delete data after configured periods",
                null,
                "Boolean",
                "false",
                "Modules",
                720
            ),
            new(
                "Compliance.DataInventory.Enabled",
                "Data Inventory",
                "مخزون البيانات",
                "Enable data inventory — categorize and document all personal data categories processed",
                null,
                "Boolean",
                "false",
                "Modules",
                730
            ),
            new(
                "Compliance.Reports.Enabled",
                "Compliance Reports",
                "تقارير الامتثال",
                "Enable compliance reporting — generate and export regulatory audit reports",
                null,
                "Boolean",
                "false",
                "Modules",
                740
            ),
            new(
                "Compliance.Reports.MaxPerMonth",
                "Max Monthly Reports",
                "الحد الأقصى للتقارير الشهرية",
                "Maximum compliance reports that can be generated per month (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                741
            ),
            new(
                "Compliance.Regulations.MaxPerTenant",
                "Max Regulation Profiles",
                "الحد الأقصى لملفات اللوائح",
                "Maximum regulation profiles a tenant can activate (-1 = unlimited)",
                null,
                "Numeric",
                "1",
                "Quotas",
                750
            ),
            new(
                "Compliance.AutoDsrExecution.Enabled",
                "Auto DSR Execution",
                "تنفيذ DSR التلقائي",
                "Enable automatic DSR execution — approved erasure/export requests are processed by background job without manual trigger",
                null,
                "Boolean",
                "false",
                "Security",
                760
            ),
            new(
                "Compliance.ConsentExpiry.Enabled",
                "Consent Expiry",
                "انتهاء صلاحية الموافقة",
                "Enable consent expiry — flag consent snapshots for re-consent when privacy policy version changes",
                null,
                "Boolean",
                "false",
                "Configuration",
                770
            ),
        ];
}

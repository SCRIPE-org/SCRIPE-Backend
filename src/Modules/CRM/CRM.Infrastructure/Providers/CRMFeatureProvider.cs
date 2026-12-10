using Core.Application.Abstractions.Seeding;

namespace CRM.Infrastructure.Providers;

/// <summary>
/// Sovereign feature & quota definition provider for the CRM module.
/// Automatically discovered by FeatureSeeder on application startup.
/// Authority: SCRIPE CRM C1 Specification & Founder Decisions D1-D6.
/// </summary>
public sealed class CRMFeatureProvider : IModuleFeatureProvider
{
    /// <summary>
    /// Module name identifier ("CRM").
    /// </summary>
    public string ModuleName => "CRM";

    /// <summary>
    /// Returns the complete list of commercial feature gates and quotas for the CRM module.
    /// </summary>
    /// <returns>Collection of feature and quota definitions.</returns>
    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ── Feature Gates (Boolean Capabilities) ──
            new(
                "CRM.Enabled",
                "CRM Module Access",
                "نظام إدارة علاقات العملاء (CRM)",
                "Master license enabling commercial CRM, sales pipelines, and account operations.",
                "الترخيص الأساسي لتشغيل نظام إدارة علاقات العملاء والعمليات التجارية وإدارة الصفقات.",
                "Boolean",
                "false",
                "CRM Operations",
                10
            ),
            new(
                "CRM.Pipelines.Custom",
                "Custom Multi-Pipeline Management",
                "إدارة مسارات صفقات متعددة ومخصصة",
                "Enables creating multiple custom commercial pipelines alongside the default pipeline.",
                "تفعيل إنشاء مسارات صفقات تجارية مخصصة متعددة إلى جانب المسار الافتراضي.",
                "Boolean",
                "false",
                "CRM Operations",
                20
            ),
            new(
                "CRM.ManagerGrants.Enabled",
                "Explicit Manager Delegation Grants",
                "منح التفويض الإداري الصريح",
                "Enables managerial record-level delegation grants with configurable per-action record visibility.",
                "تفعيل منح التفويض الإداري المؤقت والصريح على مستوى السجلات مع صلاحيات رؤية قابلة للتخصيص لكل إجراء.",
                "Boolean",
                "false",
                "CRM Operations",
                30
            ),
            new(
                "CRM.Activities.Enabled",
                "CRM Activity & Timeline Tracking",
                "تتبع الأنشطة والجدول الزمني للعملاء",
                "Enables call, meeting, note, and email interaction logging on CRM records.",
                "تفعيل تسجيل المكالمات والاجتماعات والملاحظات وسجل التفاعل مع العملاء.",
                "Boolean",
                "false",
                "CRM Operations",
                40
            ),
            new(
                "CRM.DataImport",
                "CRM Bulk Data Import & Migration",
                "استيراد وترحيل بيانات المبيعات الجماعي",
                "Enables schema-aware XLSX/CSV bulk import and multi-sheet CRM migration workbooks.",
                "تفعيل الاستيراد الجماعي والترحيل متعدد الأوراق لبيانات نظام إدارة علاقات العملاء.",
                "Boolean",
                "false",
                "CRM Operations",
                45
            ),
            // ── Quotas & Quantitative Tier Limits (Numeric Limits) ──
            new(
                "CRM.MaxPipelines",
                "Maximum Commercial Pipelines",
                "الحد الأقصى لمسارات الصفقات",
                "Maximum number of active commercial pipelines permitted per tenant.",
                "الحد الأقصى لعدد مسارات الصفقات التجارية النشطة المسموح بها للمستأجر.",
                "Numeric",
                "1",
                "CRM Quotas",
                50
            ),
            new(
                "CRM.MaxLeads",
                "Maximum Active Leads Quota",
                "سعة العملاء المحتملين النشطين",
                "Maximum number of active un-converted leads stored in tenant portfolio (-1 = unlimited).",
                "الحد الأقصى لعدد العملاء المحتملين غير المحولين في محفظة المستأجر (-1 = غير محدود).",
                "Numeric",
                "-1",
                "CRM Quotas",
                60
            ),
            new(
                "CRM.MaxOpportunities",
                "Maximum Active Deals Quota",
                "سعة الصفقات والفرص التجارية النشطة",
                "Maximum active open commercial opportunities in tenant pipelines (-1 = unlimited).",
                "الحد الأقصى لعدد الفرص والصفقات التجارية المفتوحة في مسارات المستأجر (-1 = غير محدود).",
                "Numeric",
                "-1",
                "CRM Quotas",
                70
            ),
        ];
}

using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Retail, IT, and CRM departmental role template definitions for development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static IReadOnlyList<(
        string Suffix,
        string NameEn,
        string NameAr,
        string DescEn,
        string DescAr,
        Func<Permission, bool> Selector
    )> GetRetailItAndCrmRoleTemplates() =>
        [
            // Store, Procurement & Retail
            (
                "STORE_MGR",
                "Pro Shop & Sports Retail Manager",
                "مدير متجر الأدوات والملابس الرياضية",
                "Manages club merchandise, racket stringing services, and sports equipment sales",
                "إدارة متجر النادي ومبيعات الملابس وخدمات صيانة وشد مضارب التنس والبادل",
                p =>
                    (
                        p.Resource == "party-people"
                        || p.Resource == "parties"
                        || p.Resource.StartsWith(
                            "catalog-pricing.",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    && p.Action == "view"
            ),
            (
                "PROCUREMENT_MGR",
                "Equipment Procurement & Supply Chain Lead",
                "مدير المشتريات والتجهيزات الرياضية",
                "Sources sports equipment, turf fertilizer, swimming chemicals, and uniforms",
                "التعاقد مع موردي المستلزمات الرياضية والأسمدة ومعدات النادي",
                p =>
                    (p.Resource == "party-organizations" && p.Action == "view")
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            // IT & Infrastructure
            (
                "IT_SUPPORT",
                "On-Premises IT & Network Technician",
                "أخصائي نظم المعلومات والشبكات بالمقر",
                "Maintains turnstile Wi-Fi, POS cash registers, scoreboard connectivity, and servers",
                "صيانة شبكات الملاعب والاتصال بنقاط البيع والشاشات وأجهزة البوابات",
                p =>
                    p.Resource.Contains("system", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("integration", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "CUSTOM_FIELDS_ADM",
                "Attributes & Taxonomy Architect",
                "مدير الحقول المخصصة وتصنيفات البيانات",
                "Customizes member registration forms, court attributes, and player medical metadata",
                "تخصيص نماذج تسجيل الأعضاء وخصائص الملاعب والبيانات الطبية",
                p =>
                    p.Resource.Contains("custom", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
            (
                "INTEGRATIONS_SPEC",
                "API & Webhook Integrations Specialist",
                "أخصائي التكامل البرمجي والربط السحابي",
                "Configures third-party payment gateways, federation API feeds, and booking webhooks",
                "إعداد بوابات الدفع الإلكتروني والربط مع أنظمة الاتحادات الرياضية",
                p =>
                    p.Resource.Contains("integration", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("webhook", StringComparison.OrdinalIgnoreCase)
            ),
            // Commercial & CRM Operations
            (
                "CRM_MANAGER",
                "Commercial CRM Manager",
                "مدير علاقات العملاء والمبيعات",
                "Manages end-to-end commercial pipeline, leads, opportunities, deals, stage overrides, and pipeline structures",
                "إدارة خطوط المبيعات والفرص البيعية وتجاوز المراحل وإعدادات نظام العملاء",
                p =>
                    p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "workspaces.crm.access"
            ),
            (
                "CRM_SALES_REP",
                "Commercial Sales Representative",
                "مندوب المبيعات والفرص التجارية",
                "Manages leads, commercial accounts, contacts, and opportunities with stage progression without stage override or pipeline management privileges",
                "متابعة العملاء والفرص البيعية وتحديث المراحل دون صلاحية التجاوز أو تعديل خطوط البيع",
                p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
                    && !(p.Resource == "crm.pipelines" && p.Action == "manage")
                    && !(
                        p.Resource == "crm.opportunities"
                        && (p.Action == "stage.override" || p.Action == "reopen")
                    )
                    && !(p.Resource == "crm.reports" && p.Action == "export")
            ),
        ];
}

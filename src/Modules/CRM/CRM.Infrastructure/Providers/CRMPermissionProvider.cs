using Core.Application.Abstractions.Seeding;

namespace CRM.Infrastructure.Providers;

/// <summary>
/// CRM module permission provider.
///
/// Owns all RBAC and polymorphic bridge permissions for CRM entities and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
/// Exactly 32 definitions: 27 HTTP route/action + 5 polymorphic bridge; zero read_all.
/// </summary>
public sealed class CRMPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Module name identifier ("CRM").
    /// </summary>
    public string ModuleName => "CRM";

    private static readonly string[] StandardCrmRoles = ["CRM_SALES_REP", "CRM_SALES_MANAGER", "CRM_SALES_OPS_ADMIN", "CRM_MANAGER"];
    private static readonly string[] ManagerAndAdminRoles = ["CRM_SALES_MANAGER", "CRM_SALES_OPS_ADMIN", "CRM_MANAGER"];
    private static readonly string[] AdminOnlyRole = ["CRM_SALES_OPS_ADMIN"];
    private static readonly string[] PlatformCommercialOpsRole = ["PLATFORM_COMMERCIAL_OPS"];

    /// <summary>
    /// Returns the complete immutable list of 33 PBAC permission definitions for the CRM module.
    /// </summary>
    /// <returns>Collection of 33 permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // === 1: crm.overview (HTTP Route/Action) ===
            new(
                Resource: "crm.overview",
                Action: "read",
                NameEn: "Read Overview",
                NameAr: "قراءة النظرة العامة",
                DescriptionEn: "View CRM dashboard overview and key metrics",
                DescriptionAr: "عرض لوحة النظرة العامة والمؤشرات الرئيسية لإدارة علاقات العملاء",
                Category: "CRM Overview",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            // === 2..5: crm.leads (HTTP Route/Action) ===
            new(
                Resource: "crm.leads",
                Action: "read",
                NameEn: "Read Leads",
                NameAr: "قراءة العملاء المحتملين",
                DescriptionEn: "View leads within assigned scope",
                DescriptionAr: "عرض العملاء المحتملين ضمن النطاق المعين",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.leads",
                Action: "create",
                NameEn: "Create Lead",
                NameAr: "إنشاء عميل محتمل",
                DescriptionEn: "Create new commercial leads",
                DescriptionAr: "إنشاء عملاء محتملين جدد",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.leads",
                Action: "update",
                NameEn: "Update Lead",
                NameAr: "تحديث عميل محتمل",
                DescriptionEn: "Edit lead details within assigned scope",
                DescriptionAr: "تعديل بيانات العميل المحتمل ضمن النطاق",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.leads",
                Action: "qualify",
                NameEn: "Qualify Lead",
                NameAr: "تأهيل عميل محتمل",
                DescriptionEn: "Qualify or disqualify lead",
                DescriptionAr: "تأهيل أو استبعاد العميل المحتمل",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            // === 5..7: crm.accounts (HTTP Route/Action) ===
            new(
                Resource: "crm.accounts",
                Action: "read",
                NameEn: "Read Accounts",
                NameAr: "قراءة الحسابات التجارية",
                DescriptionEn: "View commercial accounts within assigned scope",
                DescriptionAr: "عرض الحسابات التجارية ضمن النطاق المعين",
                Category: "CRM Accounts",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.accounts",
                Action: "create",
                NameEn: "Create Account",
                NameAr: "إنشاء حساب تجاري",
                DescriptionEn: "Create new commercial accounts linked to organizations",
                DescriptionAr: "إنشاء حساب تجاري جديد مرتبط بمنظمة",
                Category: "CRM Accounts",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.accounts",
                Action: "update",
                NameEn: "Update Account",
                NameAr: "تحديث حساب تجاري",
                DescriptionEn: "Update commercial account overlay information",
                DescriptionAr: "تحديث البيانات التجارية للحساب",
                Category: "CRM Accounts",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            // === 8..9: crm.contacts (HTTP Route/Action) ===
            new(
                Resource: "crm.contacts",
                Action: "read",
                NameEn: "Read Contacts",
                NameAr: "قراءة جهات الاتصال",
                DescriptionEn: "View CRM contacts within assigned scope",
                DescriptionAr: "عرض جهات الاتصال ضمن النطاق المعين",
                Category: "CRM Contacts",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.contacts",
                Action: "create",
                NameEn: "Create Contact",
                NameAr: "إنشاء جهة اتصال",
                DescriptionEn: "Create new CRM contact records linked to parties",
                DescriptionAr: "إنشاء جهة اتصال تجارية جديدة",
                Category: "CRM Contacts",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            // === 10..16: crm.opportunities (HTTP Route/Action) ===
            new(
                Resource: "crm.opportunities",
                Action: "read",
                NameEn: "Read Opportunities",
                NameAr: "قراءة الفرص البيعية",
                DescriptionEn: "View commercial opportunities within assigned scope",
                DescriptionAr: "عرض الفرص البيعية ضمن النطاق المعين",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.opportunities",
                Action: "create",
                NameEn: "Create Opportunity",
                NameAr: "إنشاء فرصة بيعية",
                DescriptionEn: "Create commercial opportunities",
                DescriptionAr: "إنشاء فرص بيعية تجارية",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.opportunities",
                Action: "update",
                NameEn: "Update Opportunity",
                NameAr: "تحديث فرصة بيعية",
                DescriptionEn: "Update opportunity parameters (excluding stage/status)",
                DescriptionAr: "تحديث معلمات الفرصة البيعية باستثناء المرحلة والحالة",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.opportunities",
                Action: "stage",
                NameEn: "Advance Opportunity Stage",
                NameAr: "تغيير مرحلة الفرصة",
                DescriptionEn: "Progress opportunity through pipeline stages in forward sequence",
                DescriptionAr: "التقدم بالفرصة عبر مراحل خط البيع",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.opportunities",
                Action: "close",
                NameEn: "Close Opportunity",
                NameAr: "إغلاق فرصة بيعية",
                DescriptionEn: "Close opportunity as Won, Lost, or Abandoned",
                DescriptionAr: "إغلاق الفرصة كفوز أو خسارة أو إلغاء",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.opportunities",
                Action: "stage.override",
                NameEn: "Override Opportunity Stage Transition",
                NameAr: "تجاوز تسلسل مرحلة الفرصة",
                DescriptionEn: "Manager privilege to jump forward or move backward across stages",
                DescriptionAr: "صلاحية إدارية لتخطي أو إرجاع مرحلة الفرصة",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: ManagerAndAdminRoles),

            new(
                Resource: "crm.opportunities",
                Action: "reopen",
                NameEn: "Reopen Opportunity",
                NameAr: "إعادة فتح فرصة مغلقة",
                DescriptionEn: "Manager privilege to reopen closed opportunities",
                DescriptionAr: "صلاحية إدارية لإعادة فتح فرصة مغلقة",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                DefaultRoles: ManagerAndAdminRoles),

            // === 17: crm.records (HTTP Route/Action) ===
            new(
                Resource: "crm.records",
                Action: "assign",
                NameEn: "Assign Records",
                NameAr: "تعيين ملكية السجلات",
                DescriptionEn: "Reassign record ownership or team assignment",
                DescriptionAr: "إعادة تعيين مالك السجل أو فريقه",
                Category: "CRM Administration",
                RequiredModule: "CRM",
                DefaultRoles: ManagerAndAdminRoles),

            // === 18..20: crm.activities (HTTP Route/Action) ===
            new(
                Resource: "crm.activities",
                Action: "read",
                NameEn: "Read Activities",
                NameAr: "قراءة الأنشطة",
                DescriptionEn: "View CRM interaction timeline events",
                DescriptionAr: "عرض الخط الزمني لتفاعلات CRM",
                Category: "CRM Activities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.activities",
                Action: "create",
                NameEn: "Log Activity",
                NameAr: "تسجيل نشاط",
                DescriptionEn: "Log calls, notes, meetings, and interactions",
                DescriptionAr: "تسجيل المكالمات والملاحظات والاجتماعات",
                Category: "CRM Activities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.activities",
                Action: "followup",
                NameEn: "Manage Activity Follow-ups",
                NameAr: "متابعة الأنشطة",
                DescriptionEn: "Schedule and complete CRM task follow-ups",
                DescriptionAr: "جدولة وإكمال متابعات الأنشطة",
                Category: "CRM Activities",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            // === 21: crm.communications (HTTP Route/Action) ===
            new(
                Resource: "crm.communications",
                Action: "send",
                NameEn: "Send CRM Communications",
                NameAr: "إرسال مراسلات تجارية",
                DescriptionEn: "Dispatch emails or messages via communication channels",
                DescriptionAr: "إرسال رسائل بريد أو مراسلات عبر القنوات",
                Category: "CRM Communications",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            // === 22..23: crm.pipelines (HTTP Route/Action) ===
            new(
                Resource: "crm.pipelines",
                Action: "read",
                NameEn: "Read Pipelines",
                NameAr: "قراءة خطوط البيع",
                DescriptionEn: "View pipeline structure and stage definitions",
                DescriptionAr: "عرض مراحل وهيكل خطوط البيع",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.pipelines",
                Action: "manage",
                NameEn: "Manage Pipelines",
                NameAr: "إدارة خطوط البيع",
                DescriptionEn: "Configure pipeline stages, exit gates, and sort orders",
                DescriptionAr: "تهيئة خطوط البيع والمراحل وشروط الخروج",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                DefaultRoles: AdminOnlyRole),

            // === 24: crm.settings (HTTP Route/Action) ===
            new(
                Resource: "crm.settings",
                Action: "manage",
                NameEn: "Manage CRM Settings",
                NameAr: "إدارة إعدادات CRM",
                DescriptionEn: "Configure lead scoring, SLAs, and tenant CRM parameters",
                DescriptionAr: "تهيئة معايير وقواعد نظام إدارة علاقات العملاء",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                DefaultRoles: AdminOnlyRole),

            // === 25..26: crm.reports (HTTP Route/Action) ===
            new(
                Resource: "crm.reports",
                Action: "read",
                NameEn: "Read CRM Reports",
                NameAr: "عرض تقارير CRM",
                DescriptionEn: "View commercial pipeline dashboards and analytics",
                DescriptionAr: "عرض لوحات مؤشرات وتحليلات المبيعات",
                Category: "CRM Reports",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.reports",
                Action: "export",
                NameEn: "Export CRM Reports",
                NameAr: "تصدير تقارير CRM",
                DescriptionEn: "Export CRM dataset summaries to CSV/Excel within scope",
                DescriptionAr: "تصدير بيانات وتقارير المبيعات",
                Category: "CRM Reports",
                RequiredModule: "CRM",
                DefaultRoles: ManagerAndAdminRoles),

            // === 27: provider.sales.fulfillment (HTTP Route/Action - PlatformOnly) ===
            new(
                Resource: "provider.sales.fulfillment",
                Action: "request",
                NameEn: "Request Commercial Fulfillment",
                NameAr: "طلب التنفيذ التجاري",
                DescriptionEn: "Initiate commercial tenant provisioning and contract fulfillment handoff",
                DescriptionAr: "بدء إجراءات تسليم العقود وتجهيز اشتراك المنصة للمستأجر",
                Category: "Platform Operations",
                RequiredModule: "CRM",
                PlatformOnly: true,
                DefaultRoles: PlatformCommercialOpsRole),

            // === 28..32: Polymorphic Bridge Permissions (Option A - Zero Core Edits) ===
            new(
                Resource: "crm.leads",
                Action: "view",
                NameEn: "View Leads Polymorphic Bridge",
                NameAr: "جسر عرض العملاء المحتملين",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.accounts",
                Action: "view",
                NameEn: "View Accounts Polymorphic Bridge",
                NameAr: "جسر عرض الحسابات",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.contacts",
                Action: "view",
                NameEn: "View Contacts Polymorphic Bridge",
                NameAr: "جسر عرض جهات الاتصال",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.contacts",
                Action: "update",
                NameEn: "Update Contact Custom Fields Bridge",
                NameAr: "جسر تحديث حقول جهة الاتصال المخصصة",
                DescriptionEn: "Polymorphic bridge authorizing CustomFields value mutation on crm.contact",
                DescriptionAr: "صلاحية جسر لتحديث الحقول المخصصة لجهات الاتصال",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles),

            new(
                Resource: "crm.opportunities",
                Action: "view",
                NameEn: "View Opportunities Polymorphic Bridge",
                NameAr: "جسر عرض الفرص البيعية",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                DefaultRoles: StandardCrmRoles)
        }.AsReadOnly();
}

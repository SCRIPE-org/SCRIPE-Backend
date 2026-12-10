using Core.Application.Abstractions.Seeding;

namespace CRM.Infrastructure.Providers;

/// <summary>
/// Activity, pipeline, settings, reports, fulfillment, and polymorphic bridge permissions for <see cref="CRMPermissionProvider"/>.
/// </summary>
public sealed partial class CRMPermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetExtendedAndBridgePermissions() =>
        [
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
                RequiredFeature: "CRM.Activities.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.activities",
                Action: "create",
                NameEn: "Log Activity",
                NameAr: "تسجيل نشاط",
                DescriptionEn: "Log calls, notes, meetings, and interactions",
                DescriptionAr: "تسجيل المكالمات والملاحظات والاجتماعات",
                Category: "CRM Activities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Activities.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.activities",
                Action: "followup",
                NameEn: "Manage Activity Follow-ups",
                NameAr: "متابعة الأنشطة",
                DescriptionEn: "Schedule and complete CRM task follow-ups",
                DescriptionAr: "جدولة وإكمال متابعات الأنشطة",
                Category: "CRM Activities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Activities.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.pipelines",
                Action: "manage",
                NameEn: "Manage Pipelines",
                NameAr: "إدارة خطوط البيع",
                DescriptionEn: "Configure pipeline stages, exit gates, and sort orders",
                DescriptionAr: "تهيئة خطوط البيع والمراحل وشروط الخروج",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: AdminOnlyRole
            ),
            // === 24..25: crm.settings & crm.roles (HTTP Route/Action) ===
            new(
                Resource: "crm.settings",
                Action: "manage",
                NameEn: "Manage CRM Settings",
                NameAr: "إدارة إعدادات CRM",
                DescriptionEn: "Configure lead scoring, SLAs, and tenant CRM parameters",
                DescriptionAr: "تهيئة معايير وقواعد نظام إدارة علاقات العملاء",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles
            ),
            new(
                Resource: "crm.workflow_roles",
                Action: "manage",
                NameEn: "Manage CRM Pipeline & Workflow Roles",
                NameAr: "إدارة أدوار خطوط البيع ومسارات العمل",
                DescriptionEn: "Create and configure decoupled CRM pipeline approval queues, members, thresholds, and delegation roles",
                DescriptionAr: "إنشاء وتهيئة أدوار الاعتماد والمراجعة في خطوط البيع وأعضائها وحدود الصلاحية المالية والتفويض البديل",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles
            ),
            new(
                Resource: "crm.leads",
                Action: "triage_unassigned",
                NameEn: "Triage & Claim Unassigned Leads",
                NameAr: "فرز واستلام العملاء المحتملين غير المعينين",
                DescriptionEn: "View and claim unassigned inbound leads in triage queues",
                DescriptionAr: "عرض واستلام العملاء المحتملين غير المعينين في قوائم الفرز",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
            new(
                Resource: "crm.grants",
                Action: "manage",
                NameEn: "Manage CRM Access Grants",
                NameAr: "إدارة صلاحيات ومنح الوصول في CRM",
                DescriptionEn: "Grant and revoke explicit manager visibility grants across teams, owners, and records",
                DescriptionAr: "منح وإلغاء صلاحيات وصول المديرين للفرق والمسؤولين والسجلات",
                Category: "CRM Administration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.ManagerGrants.Enabled",
                DefaultRoles: ManagerAndAdminRoles
            ),
            new(
                Resource: "crm.approvals",
                Action: "decide",
                NameEn: "Decide CRM Commercial Approvals",
                NameAr: "البت في الاعتمادات التجارية",
                DescriptionEn: "Approve or reject commercial stage transitions requiring executive or finance sign-off",
                DescriptionAr: "اعتماد أو رفض انتقالات المراحل التجارية التي تتطلب موافقة إدارية أو مالية",
                Category: "CRM Administration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.fulfillment",
                Action: "request",
                NameEn: "Request Deal Fulfillment Handoff",
                NameAr: "طلب تسليم وتنفيذ الصفقة",
                DescriptionEn: "Initiate downstream venue, academy, or billing fulfillment from closed-won opportunities",
                DescriptionAr: "بدء إجراءات تسليم وتنفيذ الصفقات المربوحة مع الوحدات الأخرى",
                Category: "CRM Administration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.pipelines",
                Action: "restricted.override",
                NameEn: "Audit Override for Restricted Pipelines",
                NameAr: "تجاوز تدقيقي لخطوط البيع المقيدة",
                DescriptionEn: "Explicit, audited administrative override to inspect restricted pipelines without direct ACL membership",
                DescriptionAr: "تجاوز إداري صريح وخاضع للتدقيق للاطلاع على خطوط البيع المقيدة دون عضوية ACL مباشرة",
                Category: "CRM Configuration",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: AdminOnlyRole
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.reports",
                Action: "export",
                NameEn: "Export CRM Reports",
                NameAr: "تصدير تقارير CRM",
                DescriptionEn: "Export CRM dataset summaries to CSV/Excel within scope",
                DescriptionAr: "تصدير بيانات وتقارير المبيعات",
                Category: "CRM Reports",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                PlatformOnly: true,
                DefaultRoles: PlatformCommercialOpsRole
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
            new(
                Resource: "crm.accounts",
                Action: "view",
                NameEn: "View Accounts Polymorphic Bridge",
                NameAr: "جسر عرض الحسابات",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.contacts",
                Action: "view",
                NameEn: "View Contacts Polymorphic Bridge",
                NameAr: "جسر عرض جهات الاتصال",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.contacts",
                Action: "update",
                NameEn: "Update Contact Custom Fields Bridge",
                NameAr: "جسر تحديث حقول جهة الاتصال المخصصة",
                DescriptionEn: "Polymorphic bridge authorizing CustomFields value mutation on crm.contact",
                DescriptionAr: "صلاحية جسر لتحديث الحقول المخصصة لجهات الاتصال",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "view",
                NameEn: "View Opportunities Polymorphic Bridge",
                NameAr: "جسر عرض الفرص البيعية",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.activities",
                Action: "view",
                NameEn: "View Activities Polymorphic Bridge",
                NameAr: "جسر عرض الأنشطة",
                DescriptionEn: "Polymorphic bridge for custom fields and cross-module reference read",
                DescriptionAr: "صلاحية جسر للحقول المخصصة ومراجع الوحدات",
                Category: "CRM Polymorphic Bridge",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Activities.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
        ];
}

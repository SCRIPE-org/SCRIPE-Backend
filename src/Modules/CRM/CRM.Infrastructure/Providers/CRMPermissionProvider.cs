using Core.Application.Abstractions.Seeding;
using Core.Application.Authorization;

namespace CRM.Infrastructure.Providers;

/// <summary>
/// CRM module permission provider.
///
/// Owns all RBAC and polymorphic bridge permissions for CRM entities and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
/// Exactly 50 definitions: 18 core + 22 extended/bridge + 10 DataExchange import/export.
/// </summary>
public sealed partial class CRMPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Module name identifier ("CRM").
    /// </summary>
    public string ModuleName => "CRM";

    private static readonly string[] StandardCrmRoles =
    [
        "CRM_SALES_REP",
        "CRM_SALES_MANAGER",
        "CRM_SALES_OPS_ADMIN",
        "CRM_MANAGER",
    ];
    private static readonly string[] ManagerAndAdminRoles =
    [
        "CRM_SALES_MANAGER",
        "CRM_SALES_OPS_ADMIN",
        "CRM_MANAGER",
    ];
    private static readonly string[] AdminOnlyRole = ["CRM_SALES_OPS_ADMIN"];
    private static readonly string[] PlatformCommercialOpsRole = ["PLATFORM_COMMERCIAL_OPS"];

    private static readonly string[] LeadSupportedRecordScopes =
    [
        RecordScopeNames.Own,
        RecordScopeNames.Unassigned,
        RecordScopeNames.Team,
        RecordScopeNames.ManagedTeams,
        RecordScopeNames.DirectReports,
        RecordScopeNames.ReportingTree,
        RecordScopeNames.PipelineAll,
        RecordScopeNames.TenantAll,
    ];

    private static readonly string[] OpportunitySupportedRecordScopes =
    [
        RecordScopeNames.Own,
        RecordScopeNames.Team,
        RecordScopeNames.ManagedTeams,
        RecordScopeNames.DirectReports,
        RecordScopeNames.ReportingTree,
        RecordScopeNames.PipelineAll,
        RecordScopeNames.TenantAll,
    ];

    private static readonly string[] StandardRecordSupportedScopes =
    [
        RecordScopeNames.Own,
        RecordScopeNames.Team,
        RecordScopeNames.ManagedTeams,
        RecordScopeNames.DirectReports,
        RecordScopeNames.ReportingTree,
        RecordScopeNames.TenantAll,
    ];

    /// <summary>
    /// Returns the complete immutable list of 50 PBAC permission definitions for the CRM module.
    /// </summary>
    /// <returns>Collection of 50 permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        GetCoreEntityPermissions()
            .Concat(GetExtendedAndBridgePermissions())
            .Concat(GetDataExchangeBridgePermissions())
            .ToList()
            .AsReadOnly();

    private static IEnumerable<PermissionDefinition> GetCoreEntityPermissions() =>
        [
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
            new(
                Resource: "crm.leads",
                Action: "create",
                NameEn: "Create Lead",
                NameAr: "إنشاء عميل محتمل",
                DescriptionEn: "Create new commercial leads",
                DescriptionAr: "إنشاء عملاء محتملين جدد",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles
            ),
            new(
                Resource: "crm.leads",
                Action: "update",
                NameEn: "Update Lead",
                NameAr: "تحديث عميل محتمل",
                DescriptionEn: "Edit lead details within assigned scope",
                DescriptionAr: "تعديل بيانات العميل المحتمل ضمن النطاق",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
            new(
                Resource: "crm.leads",
                Action: "qualify",
                NameEn: "Qualify Lead",
                NameAr: "تأهيل عميل محتمل",
                DescriptionEn: "Qualify or disqualify lead",
                DescriptionAr: "تأهيل أو استبعاد العميل المحتمل",
                Category: "CRM Leads",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.accounts",
                Action: "create",
                NameEn: "Create Account",
                NameAr: "إنشاء حساب تجاري",
                DescriptionEn: "Create new commercial accounts linked to organizations",
                DescriptionAr: "إنشاء حساب تجاري جديد مرتبط بمنظمة",
                Category: "CRM Accounts",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles
            ),
            new(
                Resource: "crm.accounts",
                Action: "update",
                NameEn: "Update Account",
                NameAr: "تحديث حساب تجاري",
                DescriptionEn: "Update commercial account overlay information",
                DescriptionAr: "تحديث البيانات التجارية للحساب",
                Category: "CRM Accounts",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.contacts",
                Action: "create",
                NameEn: "Create Contact",
                NameAr: "إنشاء جهة اتصال",
                DescriptionEn: "Create new CRM contact records linked to parties",
                DescriptionAr: "إنشاء جهة اتصال تجارية جديدة",
                Category: "CRM Contacts",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "create",
                NameEn: "Create Opportunity",
                NameAr: "إنشاء فرصة بيعية",
                DescriptionEn: "Create commercial opportunities",
                DescriptionAr: "إنشاء فرص بيعية تجارية",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles
            ),
            new(
                Resource: "crm.opportunities",
                Action: "update",
                NameEn: "Update Opportunity",
                NameAr: "تحديث فرصة بيعية",
                DescriptionEn: "Update opportunity parameters (excluding stage/status)",
                DescriptionAr: "تحديث معلمات الفرصة البيعية باستثناء المرحلة والحالة",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "stage",
                NameEn: "Advance Opportunity Stage",
                NameAr: "تغيير مرحلة الفرصة",
                DescriptionEn: "Progress opportunity through pipeline stages in forward sequence",
                DescriptionAr: "التقدم بالفرصة عبر مراحل خط البيع",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "close",
                NameEn: "Close Opportunity",
                NameAr: "إغلاق فرصة بيعية",
                DescriptionEn: "Close opportunity as Won, Lost, or Abandoned",
                DescriptionAr: "إغلاق الفرصة كفوز أو خسارة أو إلغاء",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "stage.override",
                NameEn: "Override Opportunity Stage Transition",
                NameAr: "تجاوز تسلسل مرحلة الفرصة",
                DescriptionEn: "Manager privilege to jump forward or move backward across stages",
                DescriptionAr: "صلاحية إدارية لتخطي أو إرجاع مرحلة الفرصة",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "reopen",
                NameEn: "Reopen Opportunity",
                NameAr: "إعادة فتح فرصة مغلقة",
                DescriptionEn: "Manager privilege to reopen closed opportunities",
                DescriptionAr: "صلاحية إدارية لإعادة فتح فرصة مغلقة",
                Category: "CRM Opportunities",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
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
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
        ];
}

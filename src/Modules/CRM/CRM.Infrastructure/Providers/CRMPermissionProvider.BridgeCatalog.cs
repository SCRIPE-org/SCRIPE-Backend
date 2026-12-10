using Core.Application.Abstractions.Seeding;

namespace CRM.Infrastructure.Providers;

/// <summary>
/// Data Exchange Studio import/export permission definitions for <see cref="CRMPermissionProvider"/>.
/// </summary>
public sealed partial class CRMPermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetDataExchangeBridgePermissions() =>
        [
            // === Data Exchange Studio (.import / .export) Permissions ===
            new(
                Resource: "crm.leads",
                Action: "import",
                NameEn: "Import Leads",
                NameAr: "استيراد العملاء المحتملين",
                DescriptionEn: "Bulk import commercial leads via Data Exchange Studio",
                DescriptionAr: "استيراد العملاء المحتملين عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.DataImport",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
            new(
                Resource: "crm.leads",
                Action: "export",
                NameEn: "Export Leads",
                NameAr: "تصدير العملاء المحتملين",
                DescriptionEn: "Export commercial leads via Data Exchange Studio",
                DescriptionAr: "تصدير العملاء المحتملين عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: LeadSupportedRecordScopes
            ),
            new(
                Resource: "crm.accounts",
                Action: "import",
                NameEn: "Import Accounts",
                NameAr: "استيراد الحسابات التجارية",
                DescriptionEn: "Bulk import commercial accounts via Data Exchange Studio",
                DescriptionAr: "استيراد الحسابات التجارية عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.DataImport",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.accounts",
                Action: "export",
                NameEn: "Export Accounts",
                NameAr: "تصدير الحسابات التجارية",
                DescriptionEn: "Export commercial accounts via Data Exchange Studio",
                DescriptionAr: "تصدير الحسابات التجارية عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.contacts",
                Action: "import",
                NameEn: "Import Contacts",
                NameAr: "استيراد جهات الاتصال",
                DescriptionEn: "Bulk import commercial contacts via Data Exchange Studio",
                DescriptionAr: "استيراد جهات الاتصال عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.DataImport",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.contacts",
                Action: "export",
                NameEn: "Export Contacts",
                NameAr: "تصدير جهات الاتصال",
                DescriptionEn: "Export commercial contacts via Data Exchange Studio",
                DescriptionAr: "تصدير جهات الاتصال عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "import",
                NameEn: "Import Opportunities",
                NameAr: "استيراد الفرص البيعية",
                DescriptionEn: "Bulk import commercial opportunities via Data Exchange Studio",
                DescriptionAr: "استيراد الفرص البيعية عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.DataImport",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.opportunities",
                Action: "export",
                NameEn: "Export Opportunities",
                NameAr: "تصدير الفرص البيعية",
                DescriptionEn: "Export commercial opportunities via Data Exchange Studio",
                DescriptionAr: "تصدير الفرص البيعية عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: OpportunitySupportedRecordScopes
            ),
            new(
                Resource: "crm.activities",
                Action: "import",
                NameEn: "Import Activities",
                NameAr: "استيراد الأنشطة التجارية",
                DescriptionEn: "Bulk import CRM timeline activities via Data Exchange Studio",
                DescriptionAr: "استيراد الأنشطة التجارية عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.DataImport",
                DefaultRoles: ManagerAndAdminRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
            new(
                Resource: "crm.activities",
                Action: "export",
                NameEn: "Export Activities",
                NameAr: "تصدير الأنشطة التجارية",
                DescriptionEn: "Export CRM timeline activities via Data Exchange Studio",
                DescriptionAr: "تصدير الأنشطة التجارية عبر استوديو تبادل البيانات",
                Category: "CRM Data Exchange",
                RequiredModule: "CRM",
                RequiredFeature: "CRM.Activities.Enabled",
                DefaultRoles: StandardCrmRoles,
                SupportedRecordScopes: StandardRecordSupportedScopes
            ),
        ];
}

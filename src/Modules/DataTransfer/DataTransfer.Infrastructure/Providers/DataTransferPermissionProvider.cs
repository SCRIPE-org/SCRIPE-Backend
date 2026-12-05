using Core.Application.Abstractions.Seeding;

namespace DataTransfer.Infrastructure.Providers;

/// <summary>
/// DataTransfer module permission provider.
/// </summary>
public sealed class DataTransferPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "DataTransfer";

    private static readonly string[] DataExchangeStandardRoles =
    [
        "SUPER_ADMIN",
        "TENANT_SUPER_ADMIN",
        "ADMIN",
        "CRM_SALES_OPS_ADMIN",
        "CRM_MANAGER",
        "CRM_SALES_MANAGER",
        "CRM_SALES_REP",
        "ACADEMY_DIRECTOR",
        "ACADEMY_ADMIN",
    ];

    private static readonly string[] DataExchangeMigrationRoles =
    [
        "SUPER_ADMIN",
        "TENANT_SUPER_ADMIN",
        "ADMIN",
        "CRM_SALES_OPS_ADMIN",
        "CRM_MANAGER",
        "CRM_SALES_MANAGER",
    ];

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            new(
                Resource: "datatransfer.jobs",
                Action: "view",
                DescriptionEn: "View data exchange jobs, progress, and download generated export or rejected workbooks.",
                DescriptionAr: "عرض مهام تبادل البيانات وتقدمها وتنزيل ملفات التصدير والأخطاء.",
                NameEn: "View Data Exchange Jobs",
                NameAr: "عرض مهام تبادل البيانات",
                Category: "Data Exchange",
                RequiredModule: "DataTransfer",
                RequiredFeature: "DataTransfer.Access",
                DefaultRoles: DataExchangeStandardRoles
            ),
            new(
                Resource: "datatransfer.jobs",
                Action: "manage",
                DescriptionEn: "Execute, inspect, dry-run, and cancel data exchange import/export jobs.",
                DescriptionAr: "تنفيذ وفحص وإلغاء مهام استيراد وتصدير البيانات.",
                NameEn: "Manage Data Exchange Jobs",
                NameAr: "إدارة مهام تبادل البيانات",
                Category: "Data Exchange",
                RequiredModule: "DataTransfer",
                RequiredFeature: "DataTransfer.Access",
                DefaultRoles: DataExchangeStandardRoles
            ),
            new(
                Resource: "datatransfer.presets",
                Action: "view",
                DescriptionEn: "View saved column mapping presets.",
                DescriptionAr: "عرض قوالب ربط الأعمدة المحفوظة.",
                NameEn: "View Mapping Presets",
                NameAr: "عرض قوالب ربط الأعمدة",
                Category: "Data Exchange",
                RequiredModule: "DataTransfer",
                RequiredFeature: "DataTransfer.Access",
                DefaultRoles: DataExchangeStandardRoles
            ),
            new(
                Resource: "datatransfer.presets",
                Action: "manage",
                DescriptionEn: "Create, update, and delete saved column mapping presets.",
                DescriptionAr: "إنشاء وتعديل وحذف قوالب ربط الأعمدة المحفوظة.",
                NameEn: "Manage Mapping Presets",
                NameAr: "إدارة قوالب ربط الأعمدة",
                Category: "Data Exchange",
                RequiredModule: "DataTransfer",
                RequiredFeature: "DataTransfer.Access",
                DefaultRoles: DataExchangeStandardRoles
            ),
            new(
                Resource: "datatransfer.migrations",
                Action: "execute",
                DescriptionEn: "Execute multi-sheet topological tenant migration workbooks.",
                DescriptionAr: "تنفيذ دفاتر ترحيل البيانات متعددة الأوراق.",
                NameEn: "Execute Multi-Sheet Migrations",
                NameAr: "تنفيذ الترحيل متعدد الأوراق",
                Category: "Data Exchange",
                RequiredModule: "DataTransfer",
                RequiredFeature: "DataTransfer.MultiSheetMigration",
                DefaultRoles: DataExchangeMigrationRoles
            ),
        }.AsReadOnly();
}

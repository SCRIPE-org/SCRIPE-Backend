using Core.Application.Abstractions.Seeding;

namespace OrganizationCore.Infrastructure.Providers;

/// <summary>
/// OrganizationCore module permission provider.
///
/// Owns all CRUD permissions for LegalEntity, BusinessUnit, Branch, Site, Department, and Team
/// and supplies them to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: legal-entities, business-units, branches, sites, departments, teams
/// </summary>
public sealed class OrganizationCorePermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "OrganizationCore";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Legal Entities ──
            new(
                Resource: "legal-entities",
                Action: "view",
                DescriptionEn: "View the list of Legal Entities and their basic information.",
                DescriptionAr: "عرض قائمة الكيانات القانونية ومعلوماتهم الأساسية.",
                NameEn: "View Legal Entities",
                NameAr: "عرض الكيانات القانونية",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "legal-entities",
                Action: "create",
                DescriptionEn: "Create new Legal Entities records.",
                DescriptionAr: "إنشاء سجلات الكيانات القانونية جديدة.",
                NameEn: "Create Legal Entities",
                NameAr: "إنشاء الكيانات القانونية",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "legal-entities",
                Action: "update",
                DescriptionEn: "Modify existing Legal Entities details.",
                DescriptionAr: "تعديل تفاصيل الكيانات القانونية الحالي.",
                NameEn: "Update Legal Entities",
                NameAr: "تعديل الكيانات القانونية",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "legal-entities",
                Action: "delete",
                DescriptionEn: "Delete a Legal Entities record (soft delete).",
                DescriptionAr: "حذف سجل الكيانات القانونية (حذف مؤقت).",
                NameEn: "Delete Legal Entities",
                NameAr: "حذف الكيانات القانونية",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            // ── Business Units ──
            new(
                Resource: "business-units",
                Action: "view",
                DescriptionEn: "View the list of Business Units and their basic information.",
                DescriptionAr: "عرض قائمة وحدات الأعمال ومعلوماتهم الأساسية.",
                NameEn: "View Business Units",
                NameAr: "عرض وحدات الأعمال",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "business-units",
                Action: "create",
                DescriptionEn: "Create new Business Units records.",
                DescriptionAr: "إنشاء سجلات وحدات الأعمال جديدة.",
                NameEn: "Create Business Units",
                NameAr: "إنشاء وحدات الأعمال",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "business-units",
                Action: "update",
                DescriptionEn: "Modify existing Business Units details.",
                DescriptionAr: "تعديل تفاصيل وحدات الأعمال الحالي.",
                NameEn: "Update Business Units",
                NameAr: "تعديل وحدات الأعمال",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "business-units",
                Action: "delete",
                DescriptionEn: "Delete a Business Units record (soft delete).",
                DescriptionAr: "حذف سجل وحدات الأعمال (حذف مؤقت).",
                NameEn: "Delete Business Units",
                NameAr: "حذف وحدات الأعمال",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            // ── Branches ──
            new(
                Resource: "branches",
                Action: "view",
                DescriptionEn: "View the list of Branches and their basic information.",
                DescriptionAr: "عرض قائمة الفروع ومعلوماتهم الأساسية.",
                NameEn: "View Branches",
                NameAr: "عرض الفروع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "branches",
                Action: "create",
                DescriptionEn: "Create new Branches records.",
                DescriptionAr: "إنشاء سجلات الفروع جديدة.",
                NameEn: "Create Branches",
                NameAr: "إنشاء الفروع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "branches",
                Action: "update",
                DescriptionEn: "Modify existing Branches details.",
                DescriptionAr: "تعديل تفاصيل الفروع الحالي.",
                NameEn: "Update Branches",
                NameAr: "تعديل الفروع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "branches",
                Action: "delete",
                DescriptionEn: "Delete a Branches record (soft delete).",
                DescriptionAr: "حذف سجل الفروع (حذف مؤقت).",
                NameEn: "Delete Branches",
                NameAr: "حذف الفروع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "branches",
                Action: "scope-override",
                DescriptionEn: "Bypass branch operational scope filtering and access all branches within the tenant.",
                DescriptionAr: "تجاوز قيود النطاق التشغيلي للفروع والوصول إلى جميع الفروع داخل المؤسسة.",
                NameEn: "Override Branch Scope",
                NameAr: "تجاوز نطاق الفروع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled",
                DefaultRoles: ["TENANT_OWNER", "TENANT_ADMIN", "ACADEMY_DIRECTOR"]
            ),
            // ── Sites ──
            new(
                Resource: "sites",
                Action: "view",
                DescriptionEn: "View the list of Sites and their basic information.",
                DescriptionAr: "عرض قائمة المواقع ومعلوماتهم الأساسية.",
                NameEn: "View Sites",
                NameAr: "عرض المواقع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "sites",
                Action: "create",
                DescriptionEn: "Create new Sites records.",
                DescriptionAr: "إنشاء سجلات المواقع جديدة.",
                NameEn: "Create Sites",
                NameAr: "إنشاء المواقع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "sites",
                Action: "update",
                DescriptionEn: "Modify existing Sites details.",
                DescriptionAr: "تعديل تفاصيل المواقع الحالي.",
                NameEn: "Update Sites",
                NameAr: "تعديل المواقع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "sites",
                Action: "delete",
                DescriptionEn: "Delete a Sites record (soft delete).",
                DescriptionAr: "حذف سجل المواقع (حذف مؤقت).",
                NameEn: "Delete Sites",
                NameAr: "حذف المواقع",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            // ── Departments ──
            new(
                Resource: "departments",
                Action: "view",
                DescriptionEn: "View the list of Departments and their basic information.",
                DescriptionAr: "عرض قائمة الأقسام ومعلوماتهم الأساسية.",
                NameEn: "View Departments",
                NameAr: "عرض الأقسام",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "departments",
                Action: "create",
                DescriptionEn: "Create new Departments records.",
                DescriptionAr: "إنشاء سجلات الأقسام جديدة.",
                NameEn: "Create Departments",
                NameAr: "إنشاء الأقسام",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "departments",
                Action: "update",
                DescriptionEn: "Modify existing Departments details.",
                DescriptionAr: "تعديل تفاصيل الأقسام الحالي.",
                NameEn: "Update Departments",
                NameAr: "تعديل الأقسام",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "departments",
                Action: "delete",
                DescriptionEn: "Delete a Departments record (soft delete).",
                DescriptionAr: "حذف سجل الأقسام (حذف مؤقت).",
                NameEn: "Delete Departments",
                NameAr: "حذف الأقسام",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            // ── Teams ──
            new(
                Resource: "teams",
                Action: "view",
                DescriptionEn: "View the list of Teams and their basic information.",
                DescriptionAr: "عرض قائمة الفرق ومعلوماتهم الأساسية.",
                NameEn: "View Teams",
                NameAr: "عرض الفرق",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "teams",
                Action: "create",
                DescriptionEn: "Create new Teams records.",
                DescriptionAr: "إنشاء سجلات الفرق جديدة.",
                NameEn: "Create Teams",
                NameAr: "إنشاء الفرق",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "teams",
                Action: "update",
                DescriptionEn: "Modify existing Teams details.",
                DescriptionAr: "تعديل تفاصيل الفرق الحالي.",
                NameEn: "Update Teams",
                NameAr: "تعديل الفرق",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
            new(
                Resource: "teams",
                Action: "delete",
                DescriptionEn: "Delete a Teams record (soft delete).",
                DescriptionAr: "حذف سجل الفرق (حذف مؤقت).",
                NameEn: "Delete Teams",
                NameAr: "حذف الفرق",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore",
                RequiredFeature: "OrganizationCore.Enabled"
            ),
        }.AsReadOnly();
}

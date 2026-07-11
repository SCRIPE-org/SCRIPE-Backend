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

    private static readonly (string Resource, string NameEn, string NameAr)[] Resources =
    [
        ("legal-entities", "Legal Entities", "الكيانات القانونية"),
        ("business-units", "Business Units", "وحدات الأعمال"),
        ("branches", "Branches", "الفروع"),
        ("sites", "Sites", "المواقع"),
        ("departments", "Departments", "الأقسام"),
        ("teams", "Teams", "الفرق"),
    ];

    private static readonly (string Action, string NameEnPrefix, string NameArPrefix, string DescEnTemplate, string DescArTemplate)[] Actions =
    [
        ("view", "View", "عرض", "View the list of {0} and their basic information.", "عرض قائمة {0} ومعلوماتهم الأساسية."),
        ("create", "Create", "إنشاء", "Create new {0} records.", "إنشاء سجلات {0} جديدة."),
        ("update", "Update", "تعديل", "Modify existing {0} details.", "تعديل تفاصيل {0} الحالي."),
        ("delete", "Delete", "حذف", "Delete a {0} record (soft delete).", "حذف سجل {0} (حذف مؤقت)."),
    ];

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        Resources
            .SelectMany(r => Actions.Select(a => new PermissionDefinition(
                Resource: r.Resource,
                Action: a.Action,
                DescriptionEn: string.Format(a.DescEnTemplate, r.NameEn),
                DescriptionAr: string.Format(a.DescArTemplate, r.NameAr),
                NameEn: $"{a.NameEnPrefix} {r.NameEn}",
                NameAr: $"{a.NameArPrefix} {r.NameAr}",
                Category: "OrganizationCore Management",
                RequiredModule: "OrganizationCore"
            )))
            .ToList()
            .AsReadOnly();
}

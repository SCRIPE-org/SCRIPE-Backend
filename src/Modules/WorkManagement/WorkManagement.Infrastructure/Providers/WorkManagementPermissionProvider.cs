using Core.Application.Abstractions.Seeding;

namespace WorkManagement.Infrastructure.Providers;

/// <summary>
/// WorkManagement module permission provider.
///
/// Owns all CRUD permissions for WorkItems and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: work-items
/// </summary>
public sealed class WorkManagementPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "WorkManagement";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── WorkItem Management ──
            new(
                Resource: "work-items",
                Action: "view",
                DescriptionEn: "View the list of workItems and their basic information.",
                DescriptionAr: "عرض قائمة WorkItems ومعلوماتهم الأساسية.",
                NameEn: "View WorkItems",
                NameAr: "عرض WorkItems",
                Category: "WorkManagement Management",
                RequiredModule: "WorkManagement",
                RequiredFeature: "WorkManagement.Enabled"
            ),
            new(
                Resource: "work-items",
                Action: "create",
                DescriptionEn: "Create new workItem records.",
                DescriptionAr: "إنشاء سجلات WorkItem جديدة.",
                NameEn: "Create WorkItem",
                NameAr: "إنشاء WorkItem",
                Category: "WorkManagement Management",
                RequiredModule: "WorkManagement",
                RequiredFeature: "WorkManagement.Enabled"
            ),
            new(
                Resource: "work-items",
                Action: "update",
                DescriptionEn: "Modify existing workItem details.",
                DescriptionAr: "تعديل تفاصيل WorkItem الحالي.",
                NameEn: "Update WorkItem",
                NameAr: "تعديل WorkItem",
                Category: "WorkManagement Management",
                RequiredModule: "WorkManagement",
                RequiredFeature: "WorkManagement.Enabled"
            ),
            new(
                Resource: "work-items",
                Action: "delete",
                DescriptionEn: "Delete a workItem record (soft delete).",
                DescriptionAr: "حذف سجل WorkItem (حذف مؤقت).",
                NameEn: "Delete WorkItem",
                NameAr: "حذف WorkItem",
                Category: "WorkManagement Management",
                RequiredModule: "WorkManagement",
                RequiredFeature: "WorkManagement.Enabled"
            ),
        }.AsReadOnly();
}

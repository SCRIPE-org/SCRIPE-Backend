using Core.Application.Abstractions.Seeding;

namespace Media.Infrastructure.Providers;

/// <summary>
/// Media module permission provider.
///
/// Owns all CRUD permissions for Medias and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: medias
/// </summary>
public sealed class MediaPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Media";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Medias Management ──
            new(
                Resource: "medias",
                Action: "view",
                DescriptionEn: "View the list of medias and their basic information.",
                DescriptionAr: "عرض قائمة Medias ومعلوماتهم الأساسية.",
                NameEn: "View Medias",
                NameAr: "عرض Medias",
                Category: "Media Management",
                RequiredModule: "Media",
                RequiredFeature: "Media.Enabled"
            ),
            new(
                Resource: "medias",
                Action: "create",
                DescriptionEn: "Create new medias records.",
                DescriptionAr: "إنشاء سجلات Medias جديدة.",
                NameEn: "Create Medias",
                NameAr: "إنشاء Medias",
                Category: "Media Management",
                RequiredModule: "Media",
                RequiredFeature: "Media.Enabled"
            ),
            new(
                Resource: "medias",
                Action: "update",
                DescriptionEn: "Modify existing medias details.",
                DescriptionAr: "تعديل تفاصيل Medias الحالي.",
                NameEn: "Update Medias",
                NameAr: "تعديل Medias",
                Category: "Media Management",
                RequiredModule: "Media",
                RequiredFeature: "Media.Enabled"
            ),
            new(
                Resource: "medias",
                Action: "delete",
                DescriptionEn: "Delete a medias record (soft delete).",
                DescriptionAr: "حذف سجل Medias (حذف مؤقت).",
                NameEn: "Delete Medias",
                NameAr: "حذف Medias",
                Category: "Media Management",
                RequiredModule: "Media",
                RequiredFeature: "Media.Enabled"
            ),
        }.AsReadOnly();
}

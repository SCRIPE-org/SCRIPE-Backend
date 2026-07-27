using Core.Application.Abstractions.Seeding;

namespace FacilityOperations.Infrastructure.Providers;

/// <summary>
/// FacilityOperations module permission provider.
///
/// Owns all CRUD permissions for VenueProfiles and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: venue-profiles
/// </summary>
public sealed class FacilityOperationsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "FacilityOperations";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── VenueProfile Management ──
            new(
                Resource: "venue-profiles",
                Action: "view",
                DescriptionEn: "View the list of venueProfiles and their basic information.",
                DescriptionAr: "عرض قائمة VenueProfiles ومعلوماتهم الأساسية.",
                NameEn: "View VenueProfiles",
                NameAr: "عرض VenueProfiles",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "venue-profiles",
                Action: "create",
                DescriptionEn: "Create new venueProfile records.",
                DescriptionAr: "إنشاء سجلات VenueProfile جديدة.",
                NameEn: "Create VenueProfile",
                NameAr: "إنشاء VenueProfile",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "venue-profiles",
                Action: "update",
                DescriptionEn: "Modify existing venueProfile details.",
                DescriptionAr: "تعديل تفاصيل VenueProfile الحالي.",
                NameEn: "Update VenueProfile",
                NameAr: "تعديل VenueProfile",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "venue-profiles",
                Action: "delete",
                DescriptionEn: "Delete a venueProfile record (soft delete).",
                DescriptionAr: "حذف سجل VenueProfile (حذف مؤقت).",
                NameEn: "Delete VenueProfile",
                NameAr: "حذف VenueProfile",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
        }.AsReadOnly();
}

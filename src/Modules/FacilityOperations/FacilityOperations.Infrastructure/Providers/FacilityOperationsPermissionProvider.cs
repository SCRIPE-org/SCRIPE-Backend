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
/// OWNED RESOURCES: venue-profiles, facilities, facility-resource-profiles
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

            // ── Facility Management ──
            new(
                Resource: "facilities",
                Action: "view",
                DescriptionEn: "View the list of facilities and their basic information.",
                DescriptionAr: "عرض قائمة المرافق ومعلوماتها الأساسية.",
                NameEn: "View Facilities",
                NameAr: "عرض المرافق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "facilities",
                Action: "create",
                DescriptionEn: "Create new facility records.",
                DescriptionAr: "إنشاء سجلات مرافق جديدة.",
                NameEn: "Create Facility",
                NameAr: "إنشاء مرفق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "facilities",
                Action: "update",
                DescriptionEn: "Modify existing facility details.",
                DescriptionAr: "تعديل تفاصيل المرفق الحالي.",
                NameEn: "Update Facility",
                NameAr: "تعديل مرفق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "facilities",
                Action: "delete",
                DescriptionEn: "Delete a facility record (soft delete).",
                DescriptionAr: "حذف سجل مرفق (حذف مؤقت).",
                NameEn: "Delete Facility",
                NameAr: "حذف مرفق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),

            // ── FacilityResourceProfile Management ──
            new(
                Resource: "facility-resource-profiles",
                Action: "view",
                DescriptionEn: "View the list of facility resource profiles and their basic information.",
                DescriptionAr: "عرض قائمة ملفات تعريف موارد المرافق ومعلوماتها الأساسية.",
                NameEn: "View Facility Resource Profiles",
                NameAr: "عرض ملفات تعريف موارد المرافق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "create",
                DescriptionEn: "Create new facility resource profile records.",
                DescriptionAr: "إنشاء سجلات ملفات تعريف موارد مرافق جديدة.",
                NameEn: "Create Facility Resource Profile",
                NameAr: "إنشاء ملف تعريف مورد مرفق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "update",
                DescriptionEn: "Modify existing facility resource profile details.",
                DescriptionAr: "تعديل تفاصيل ملف تعريف مورد المرفق الحالي.",
                NameEn: "Update Facility Resource Profile",
                NameAr: "تعديل ملف تعريف مورد مرفق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "delete",
                DescriptionEn: "Delete a facility resource profile record (soft delete).",
                DescriptionAr: "حذف سجل ملف تعريف مورد مرفق (حذف مؤقت).",
                NameEn: "Delete Facility Resource Profile",
                NameAr: "حذف ملف تعريف مورد مرفق",
                Category: "FacilityOperations Management",
                RequiredModule: "FacilityOperations"
            ),
        }.AsReadOnly();
}

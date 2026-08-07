using Core.Application.Abstractions.Seeding;

namespace ResourceSchedulingBooking.Infrastructure.Providers;

/// <summary>
/// ResourceSchedulingBooking module permission provider.
///
/// Owns all CRUD permissions for SchedulableResources and supplies them
/// to the global PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// Adding new entities: append PermissionDefinition entries here.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: schedulable-resources, availability-calendars, availability-exceptions
/// </summary>
public sealed class ResourceSchedulingBookingPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "ResourceSchedulingBooking";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── SchedulableResource Management ──
            new(
                Resource: "schedulable-resources",
                Action: "view",
                DescriptionEn: "View the list of schedulableResources and their basic information.",
                DescriptionAr: "عرض قائمة SchedulableResources ومعلوماتهم الأساسية.",
                NameEn: "View SchedulableResources",
                NameAr: "عرض SchedulableResources",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "create",
                DescriptionEn: "Create new schedulableResource records.",
                DescriptionAr: "إنشاء سجلات SchedulableResource جديدة.",
                NameEn: "Create SchedulableResource",
                NameAr: "إنشاء SchedulableResource",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "update",
                DescriptionEn: "Modify existing schedulableResource details.",
                DescriptionAr: "تعديل تفاصيل SchedulableResource الحالي.",
                NameEn: "Update SchedulableResource",
                NameAr: "تعديل SchedulableResource",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "delete",
                DescriptionEn: "Delete a schedulableResource record (soft delete).",
                DescriptionAr: "حذف سجل SchedulableResource (حذف مؤقت).",
                NameEn: "Delete SchedulableResource",
                NameAr: "حذف SchedulableResource",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),

            // ── Availability Management (Slice B) ──
            // Only the actions the two Slice B commands actually use are listed here — no
            // unused view/update/delete rows. Continues the generic shipped convention (no
            // module-kebab prefix) per the Decision Register D-02 2026-08-07 changelog entry:
            // Slice B does not retroactively apply D-02's {module-kebab}.{capability}.{view|manage}
            // shape to this module.
            new(
                Resource: "availability-calendars",
                Action: "create",
                DescriptionEn: "Define a resource's base weekly availability calendar and windows.",
                DescriptionAr: "تحديد تقويم التوفر الأسبوعي الأساسي للمورد ونوافذه.",
                NameEn: "Define Availability Calendar",
                NameAr: "تحديد تقويم التوفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "create",
                DescriptionEn: "Create a dated availability exception (opening or closure override) for a resource.",
                DescriptionAr: "إنشاء استثناء توفر مؤرخ (فتح أو إغلاق استثنائي) لمورد.",
                NameEn: "Create Availability Exception",
                NameAr: "إنشاء استثناء توفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
        }.AsReadOnly();
}

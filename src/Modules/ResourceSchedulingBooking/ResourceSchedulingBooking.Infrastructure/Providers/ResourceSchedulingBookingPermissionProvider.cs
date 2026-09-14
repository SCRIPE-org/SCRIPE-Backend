using Core.Application.Abstractions.Seeding;

namespace ResourceSchedulingBooking.Infrastructure.Providers;

/// <summary>
/// Defines and registers access control permissions for the ResourceSchedulingBooking module.
/// </summary>
/// <remarks>
/// Owns permission definitions for bookable resource management, operational calendars,
/// reservation lifecycles, and scheduled maintenance windows. Discovered at application startup
/// via <see cref="IModulePermissionProvider"/> for automatic database permission seeding.
/// </remarks>
public sealed partial class ResourceSchedulingBookingPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Gets the unique logical module name associated with these permissions.
    /// </summary>
    public string ModuleName => "ResourceSchedulingBooking";

    /// <summary>
    /// Returns the complete list of permission definitions owned by the ResourceSchedulingBooking module.
    /// </summary>
    /// <returns>A read-only list containing all resource, availability, and lifecycle permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        var permissions = new List<PermissionDefinition>();
        permissions.AddRange(GetCorePermissions());
        permissions.AddRange(GetLifecyclePermissions());
        return permissions.AsReadOnly();
    }

    /// <summary>
    /// Retrieves permission definitions governing schedulable resources and base availability configurations.
    /// </summary>
    /// <returns>A collection of permission definitions covering resources, weekly calendars, and exception rules.</returns>
    private static IEnumerable<PermissionDefinition> GetCorePermissions() =>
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

            // ── Availability Management ──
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
                Resource: "availability-calendars",
                Action: "view",
                DescriptionEn: "View availability calendars and their weekly windows.",
                DescriptionAr: "عرض تقاويم التوفر ونوافذها الأسبوعية.",
                NameEn: "View Availability Calendars",
                NameAr: "عرض تقاويم التوفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "availability-calendars",
                Action: "update",
                DescriptionEn: "Modify an existing availability calendar's windows or effective range.",
                DescriptionAr: "تعديل نوافذ تقويم التوفر أو نطاقه الفعّال.",
                NameEn: "Update Availability Calendar",
                NameAr: "تعديل تقويم التوفر",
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
            new(
                Resource: "availability-search",
                Action: "view",
                DescriptionEn: "Preview a published resource's availability and remaining capacity.",
                DescriptionAr: "معاينة توفر المورد المنشور وسعته المتبقية.",
                NameEn: "Search Availability",
                NameAr: "البحث في التوفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "view",
                DescriptionEn: "View dated availability exceptions (opening or closure overrides) for resources.",
                DescriptionAr: "عرض استثناءات التوفر المؤرخة (فتح أو إغلاق استثنائي) للموارد.",
                NameEn: "View Availability Exceptions",
                NameAr: "عرض استثناءات التوفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "update",
                DescriptionEn: "Modify an existing dated availability exception for a resource.",
                DescriptionAr: "تعديل استثناء توفر مؤرخ حالي لمورد.",
                NameEn: "Update Availability Exception",
                NameAr: "تعديل استثناء التوفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
        };
}

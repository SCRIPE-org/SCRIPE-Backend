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
/// OWNED RESOURCES: schedulable-resources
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
        }.AsReadOnly();
}

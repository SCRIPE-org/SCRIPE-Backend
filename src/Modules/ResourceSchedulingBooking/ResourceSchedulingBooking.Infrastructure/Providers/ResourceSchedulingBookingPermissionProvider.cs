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
/// OWNED RESOURCES: schedulable-resources, availability-calendars, availability-exceptions,
/// reservations, booking-requests, booking-holds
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
            // Read (.view) rows were added alongside the GET endpoints that back them (Slice B
            // read-side work package). Continues the generic shipped convention (no module-kebab
            // prefix) per the Decision Register D-02 2026-08-07 changelog entry: Slice B does not
            // retroactively apply D-02's {module-kebab}.{capability}.{view|manage} shape to this
            // module.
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
                Resource: "availability-exceptions",
                Action: "view",
                DescriptionEn: "View dated availability exceptions (opening or closure overrides) for resources.",
                DescriptionAr: "عرض استثناءات التوفر المؤرخة (فتح أو إغلاق استثنائي) للموارد.",
                NameEn: "View Availability Exceptions",
                NameAr: "عرض استثناءات التوفر",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),

            // ── Booking Lifecycle (Slice B: T01-T04) ──
            // Only the "create" action each of the 3 commands actually performs is listed — same
            // rationale as Availability Management above (D-02 2026-08-07 changelog entry).
            new(
                Resource: "reservations",
                Action: "create",
                DescriptionEn: "Create a booking draft (Reservation) for a schedulable resource.",
                DescriptionAr: "إنشاء مسودة حجز (Reservation) لمورد قابل للجدولة.",
                NameEn: "Create Reservation Draft",
                NameAr: "إنشاء مسودة حجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "view",
                DescriptionEn: "View reservations and their booking details.",
                DescriptionAr: "عرض الحجوزات وتفاصيلها.",
                NameEn: "View Reservations",
                NameAr: "عرض الحجوزات",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "booking-requests",
                Action: "create",
                DescriptionEn: "Submit a booking draft as a formal request.",
                DescriptionAr: "تقديم مسودة الحجز كطلب رسمي.",
                NameEn: "Request Booking",
                NameAr: "تقديم طلب حجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "booking-requests",
                Action: "view",
                DescriptionEn: "View booking requests.",
                DescriptionAr: "عرض طلبات الحجز.",
                NameEn: "View Booking Requests",
                NameAr: "عرض طلبات الحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "booking-holds",
                Action: "create",
                DescriptionEn: "Create a hold — atomically allocate capacity and a quota slot for a booking request.",
                DescriptionAr: "إنشاء حجز مؤقت — تخصيص السعة وحصة الحصة لطلب الحجز بشكل ذري.",
                NameEn: "Create Booking Hold",
                NameAr: "إنشاء حجز مؤقت",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "booking-holds",
                Action: "view",
                DescriptionEn: "View booking holds.",
                DescriptionAr: "عرض الحجوزات المؤقتة.",
                NameEn: "View Booking Holds",
                NameAr: "عرض الحجوزات المؤقتة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
        }.AsReadOnly();
}

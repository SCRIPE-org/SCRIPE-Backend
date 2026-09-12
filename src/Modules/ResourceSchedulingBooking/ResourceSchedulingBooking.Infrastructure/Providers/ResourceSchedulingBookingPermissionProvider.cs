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
/// reservations, booking-requests, booking-holds, blackouts, maintenance-blocks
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
            // Pre-existing gap, unrelated to today's work — found by
            // EntityExistenceRegistryCompletenessTests.EveryRegisteredEntityType_HasViewAndUpdatePermissionsSeeded,
            // which only started checking this specific invariant today.
            // "reservations" has been registered as a custom-fields entity type
            // (resourceschedulingbooking.reservation) since an earlier phase, but
            // never had an .update permission at all — SaveEntityCustomFieldValuesCommandHandler
            // requires "{resource}.update" unconditionally, so every custom-field
            // value save against a reservation has 403'd for every role, including
            // SuperAdmin, since the day that entity type was registered. Does not
            // grant authority over the reservation's own booking fields.
            new(
                Resource: "reservations",
                Action: "update",
                DescriptionEn: "Update custom field values recorded against a reservation.",
                DescriptionAr: "تحديث قيم الحقول المخصصة المسجلة على الحجز.",
                NameEn: "Update Reservation Custom Fields",
                NameAr: "تحديث الحقول المخصصة للحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "confirm",
                DescriptionEn: "Confirm a held reservation (T06) — converts the hold and consumes the quota slot.",
                DescriptionAr: "تأكيد حجز محجوز مؤقتًا (T06) — يحوّل الحجز المؤقت ويستهلك حصة الحجز.",
                NameEn: "Confirm Reservation",
                NameAr: "تأكيد الحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "check-in",
                DescriptionEn: "Check in a confirmed reservation when the customer arrives (T09).",
                DescriptionAr: "تسجيل وصول العميل لحجز مؤكد (T09).",
                NameEn: "Check In Reservation",
                NameAr: "تسجيل الوصول للحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "complete",
                DescriptionEn: "Complete a checked-in reservation and close its live resource allocation (T10).",
                DescriptionAr: "إكمال حجز تم تسجيل الوصول إليه وإغلاق تخصيص المورد النشط (T10).",
                NameEn: "Complete Reservation",
                NameAr: "إكمال الحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "no-show",
                DescriptionEn: "Mark a confirmed reservation as a no-show with a mandatory reason (T12).",
                DescriptionAr: "تسجيل الحجز المؤكد كعدم حضور مع سبب إلزامي (T12).",
                NameEn: "Mark Reservation No-show",
                NameAr: "تسجيل عدم الحضور للحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations", Action: "cancel",
                DescriptionEn: "Cancel an eligible reservation before check-in (T13).",
                DescriptionAr: "إلغاء حجز مؤهل قبل تسجيل الوصول (T13).",
                NameEn: "Cancel Reservation", NameAr: "إلغاء الحجز",
                Category: "ResourceSchedulingBooking Management", RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations", Action: "reschedule",
                DescriptionEn: "Reschedule a confirmed reservation after securing target capacity (T14).",
                DescriptionAr: "إعادة جدولة حجز مؤكد بعد تأمين سعة الهدف (T14).",
                NameEn: "Reschedule Reservation", NameAr: "إعادة جدولة الحجز",
                Category: "ResourceSchedulingBooking Management", RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations", Action: "change-resource",
                DescriptionEn: "Move a confirmed reservation to another resource after securing target capacity (T15).",
                DescriptionAr: "نقل حجز مؤكد إلى مورد آخر بعد تأمين سعة الهدف (T15).",
                NameEn: "Change Reservation Resource", NameAr: "تغيير مورد الحجز",
                Category: "ResourceSchedulingBooking Management", RequiredModule: "ResourceSchedulingBooking"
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

            // ── Blackout Management ──
            // Blackout is an ordinary operational record (Architecture Map §7 precedence-chain
            // layer 3) with no create/view-only constraint, so it follows the full four-action
            // schedulable-resources shape above rather than the create/view-only shape used by
            // reservations/booking-requests/booking-holds.
            new(
                Resource: "blackouts",
                Action: "view",
                DescriptionEn: "View the list of blackouts and their basic information.",
                DescriptionAr: "عرض قائمة فترات الإغلاق ومعلوماتها الأساسية.",
                NameEn: "View Blackouts",
                NameAr: "عرض فترات الإغلاق",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "blackouts",
                Action: "create",
                DescriptionEn: "Create new blackout records.",
                DescriptionAr: "إنشاء سجلات جديدة لفترات الإغلاق.",
                NameEn: "Create Blackout",
                NameAr: "إنشاء فترة الإغلاق",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "blackouts",
                Action: "update",
                DescriptionEn: "Modify existing blackout details.",
                DescriptionAr: "تعديل تفاصيل فترة الإغلاق الحالية.",
                NameEn: "Update Blackout",
                NameAr: "تعديل فترة الإغلاق",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "blackouts",
                Action: "delete",
                DescriptionEn: "Delete a blackout record (soft delete).",
                DescriptionAr: "حذف سجل فترة الإغلاق (حذف مؤقت).",
                NameEn: "Delete Blackout",
                NameAr: "حذف فترة الإغلاق",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),

            // ── MaintenanceBlock Management ──
            // MaintenanceBlock is structurally a twin of Blackout (Architecture Map §7
            // precedence-chain layer 4) and is likewise an ordinary operational record, so it
            // gets the same full four-action shape.
            new(
                Resource: "maintenance-blocks",
                Action: "view",
                DescriptionEn: "View the list of maintenanceBlocks and their basic information.",
                DescriptionAr: "عرض قائمة فترات الصيانة ومعلوماتها الأساسية.",
                NameEn: "View MaintenanceBlocks",
                NameAr: "عرض فترات الصيانة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "create",
                DescriptionEn: "Create new maintenanceBlock records.",
                DescriptionAr: "إنشاء سجلات جديدة لفترات الصيانة.",
                NameEn: "Create MaintenanceBlock",
                NameAr: "إنشاء فترة الصيانة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "update",
                DescriptionEn: "Modify existing maintenanceBlock details.",
                DescriptionAr: "تعديل تفاصيل فترة الصيانة الحالية.",
                NameEn: "Update MaintenanceBlock",
                NameAr: "تعديل فترة الصيانة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "delete",
                DescriptionEn: "Delete a maintenanceBlock record (soft delete).",
                DescriptionAr: "حذف سجل فترة الصيانة (حذف مؤقت).",
                NameEn: "Delete MaintenanceBlock",
                NameAr: "حذف فترة الصيانة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
        }.AsReadOnly();
}

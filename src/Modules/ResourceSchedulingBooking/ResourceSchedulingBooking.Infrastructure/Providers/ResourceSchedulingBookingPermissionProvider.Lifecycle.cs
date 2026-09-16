using Core.Application.Abstractions.Seeding;

namespace ResourceSchedulingBooking.Infrastructure.Providers;

public sealed partial class ResourceSchedulingBookingPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Retrieves permission definitions governing the reservation booking lifecycle and operational resource blockages.
    /// </summary>
    /// <returns>A collection of permission definitions covering reservations, requests, holds, blackouts, and maintenance windows.</returns>
    private static IEnumerable<PermissionDefinition> GetLifecyclePermissions() =>
        new List<PermissionDefinition>
        {
            new(
                Resource: "venue-attention",
                Action: "view",
                DescriptionEn: "View truthful, operationally-scoped Venue attention signals.",
                DescriptionAr: "عرض إشارات الانتباه التشغيلية للمنشأة ضمن نطاق البيانات المسموح.",
                NameEn: "View Venue Attention",
                NameAr: "عرض تنبيهات تشغيل المنشأة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            // ── Booking Lifecycle (Reservations, Requests, Holds) ──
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
                Resource: "reservations",
                Action: "cancel",
                DescriptionEn: "Cancel an eligible reservation before check-in (T13).",
                DescriptionAr: "إلغاء حجز مؤهل قبل تسجيل الوصول (T13).",
                NameEn: "Cancel Reservation",
                NameAr: "إلغاء الحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "reschedule",
                DescriptionEn: "Reschedule a confirmed reservation after securing target capacity (T14).",
                DescriptionAr: "إعادة جدولة حجز مؤكد بعد تأمين سعة الهدف (T14).",
                NameEn: "Reschedule Reservation",
                NameAr: "إعادة جدولة الحجز",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
            new(
                Resource: "reservations",
                Action: "change-resource",
                DescriptionEn: "Move a confirmed reservation to another resource after securing target capacity (T15).",
                DescriptionAr: "نقل حجز مؤكد إلى مورد آخر بعد تأمين سعة الهدف (T15).",
                NameEn: "Change Reservation Resource",
                NameAr: "تغيير مورد الحجز",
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

            // ── Operational Blackouts ──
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

            // ── Maintenance Blocks ──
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
            new(
                Resource: "venue.scope",
                Action: "override",
                DescriptionEn: "Bypass Site, Facility and Resource data-scope filtering within the current tenant. Every use is audited.",
                DescriptionAr: "تجاوز تصفية نطاق البيانات للموقع والمنشأة والمورد داخل المستأجر الحالي. يتم تدقيق كل استخدام.",
                NameEn: "Override Venue Operational Scope",
                NameAr: "تجاوز نطاق تشغيل المنشأة",
                Category: "ResourceSchedulingBooking Management",
                RequiredModule: "ResourceSchedulingBooking"
            ),
        };
}

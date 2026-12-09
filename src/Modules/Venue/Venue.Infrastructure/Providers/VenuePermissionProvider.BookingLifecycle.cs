using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>Modular permission group definitions for <see cref="VenuePermissionProvider"/>.</summary>
public sealed partial class VenuePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetBookingLifecyclePermissions() =>
        [
            new(
                Resource: "reservations",
                Action: "view",
                DescriptionEn: "View reservations and booking schedule.",
                DescriptionAr: "عرض الحجوزات وجدول الحجز اليومي.",
                NameEn: "View Reservations",
                NameAr: "عرض الحجوزات",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "create",
                DescriptionEn: "Create reservation booking drafts.",
                DescriptionAr: "إنشاء مسودات حجز للموارد.",
                NameEn: "Create Reservation Draft",
                NameAr: "إنشاء مسودة حجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "update",
                DescriptionEn: "Update reservation details and custom fields.",
                DescriptionAr: "تعديل تفاصيل الحجز والحقول المخصصة.",
                NameEn: "Update Reservation",
                NameAr: "تعديل الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "confirm",
                DescriptionEn: "Confirm held reservations and process booking confirmation.",
                DescriptionAr: "تأكيد الحجوزات المؤقتة وتثبيت الحجز.",
                NameEn: "Confirm Reservation",
                NameAr: "تأكيد الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "check-in",
                DescriptionEn: "Check in guests or participants upon arrival.",
                DescriptionAr: "تسجيل وصول الضيوف أو المشاركين في المرفق.",
                NameEn: "Check In Reservation",
                NameAr: "تسجيل الوصول للحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "complete",
                DescriptionEn: "Complete checked-in reservations and release resource allocation.",
                DescriptionAr: "إكمال الحجز وتحرير تخصيص المورد بعد انتهاء الوقت.",
                NameEn: "Complete Reservation",
                NameAr: "إكمال الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "cancel",
                DescriptionEn: "Cancel an active or pending reservation.",
                DescriptionAr: "إلغاء حجز نشط أو معلق.",
                NameEn: "Cancel Reservation",
                NameAr: "إلغاء الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "reschedule",
                DescriptionEn: "Reschedule reservation to another date or time slot.",
                DescriptionAr: "إعادة جدولة الحجز إلى موعد أو وقت آخر.",
                NameEn: "Reschedule Reservation",
                NameAr: "إعادة جدولة الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "no-show",
                DescriptionEn: "Mark player as no-show with reason.",
                DescriptionAr: "تسجيل حالة عدم حضور اللاعب مع ذكر السبب.",
                NameEn: "Mark Reservation No-show",
                NameAr: "تسجيل عدم الحضور",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "reservations",
                Action: "change-resource",
                DescriptionEn: "Move reservation to another resource or space.",
                DescriptionAr: "نقل الحجز إلى مورد أو مساحة أخرى.",
                NameEn: "Change Reservation Resource",
                NameAr: "تغيير مورد الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "booking-holds",
                Action: "create",
                DescriptionEn: "Create temporary atomic capacity hold on slot.",
                DescriptionAr: "حجز مؤقت ذري لفترة زمنية محددة.",
                NameEn: "Create Booking Hold",
                NameAr: "إنشاء حجز مؤقت",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "booking-holds",
                Action: "view",
                DescriptionEn: "View active booking holds and expiration timers.",
                DescriptionAr: "عرض الحجوزات المؤقتة النشطة ومؤقت انتهائها.",
                NameEn: "View Booking Holds",
                NameAr: "عرض الحجوزات المؤقتة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            // ── Operational Maintenance & Blackouts ──
        ];
}

using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>Modular permission group definitions for <see cref="VenuePermissionProvider"/>.</summary>
public sealed partial class VenuePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetOperationalAndRequestPermissions() =>
        [
            new(
                Resource: "blackouts",
                Action: "view",
                DescriptionEn: "View blackout periods and venue closures.",
                DescriptionAr: "عرض فترات الإغلاق الشامل للمنشأة.",
                NameEn: "View Blackouts",
                NameAr: "عرض فترات الإغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "blackouts",
                Action: "create",
                DescriptionEn: "Create blackout periods.",
                DescriptionAr: "إنشاء فترة إغلاق للمنشأة.",
                NameEn: "Create Blackout",
                NameAr: "إنشاء فترة إغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "blackouts",
                Action: "update",
                DescriptionEn: "Update blackout periods.",
                DescriptionAr: "تعديل فترة إغلاق للمنشأة.",
                NameEn: "Update Blackout",
                NameAr: "تعديل فترة إغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "blackouts",
                Action: "delete",
                DescriptionEn: "Delete blackout periods.",
                DescriptionAr: "حذف فترة إغلاق للمنشأة.",
                NameEn: "Delete Blackout",
                NameAr: "حذف فترة إغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "view",
                DescriptionEn: "View resource maintenance schedules.",
                DescriptionAr: "عرض جداول صيانة الموارد والمعدات.",
                NameEn: "View Maintenance Blocks",
                NameAr: "عرض فترات الصيانة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "create",
                DescriptionEn: "Schedule resource maintenance windows.",
                DescriptionAr: "جدولة فترات صيانة للموارد والمرافق.",
                NameEn: "Create Maintenance Block",
                NameAr: "إنشاء فترة صيانة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "update",
                DescriptionEn: "Update resource maintenance windows.",
                DescriptionAr: "تعديل فترات صيانة للموارد والمرافق.",
                NameEn: "Update Maintenance Block",
                NameAr: "تعديل فترة صيانة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "delete",
                DescriptionEn: "Delete resource maintenance windows.",
                DescriptionAr: "حذف فترات صيانة للموارد والمرافق.",
                NameEn: "Delete Maintenance Block",
                NameAr: "حذف فترة صيانة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            // ── Booking Requests ──
            new(
                Resource: "booking-requests",
                Action: "view",
                DescriptionEn: "View booking requests and submission details.",
                DescriptionAr: "عرض طلبات الحجز وتفاصيل التقديم.",
                NameEn: "View Booking Requests",
                NameAr: "عرض طلبات الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "booking-requests",
                Action: "create",
                DescriptionEn: "Submit new booking requests.",
                DescriptionAr: "تقديم طلبات حجز جديدة.",
                NameEn: "Create Booking Request",
                NameAr: "إنشاء طلب حجز",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
        ];
}

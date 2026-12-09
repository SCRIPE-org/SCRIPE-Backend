using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>Modular permission group definitions for <see cref="VenuePermissionProvider"/>.</summary>
public sealed partial class VenuePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetResourceAndAvailabilityPermissions() =>
        [
            new(
                Resource: "facility-resource-profiles",
                Action: "view",
                DescriptionEn: "View facility resource profiles and layout configurations.",
                DescriptionAr: "عرض ملفات تعريف موارد المنشأة وتخطيطات المساحات.",
                NameEn: "View Resource Profiles",
                NameAr: "عرض ملفات تعريف الموارد",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "create",
                DescriptionEn: "Create new facility resource profiles.",
                DescriptionAr: "إنشاء ملفات تعريف موارد للمنشآت.",
                NameEn: "Create Resource Profile",
                NameAr: "إنشاء ملف تعريف مورد",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "update",
                DescriptionEn: "Modify existing facility resource profile details.",
                DescriptionAr: "تعديل تفاصيل ملف تعريف المورد.",
                NameEn: "Update Resource Profile",
                NameAr: "تعديل ملف تعريف مورد",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "delete",
                DescriptionEn: "Delete a facility resource profile record.",
                DescriptionAr: "حذف ملف تعريف المورد.",
                NameEn: "Delete Resource Profile",
                NameAr: "حذف ملف تعريف مورد",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "view",
                DescriptionEn: "View bookable resources, spaces, and equipment.",
                DescriptionAr: "عرض الموارد والمساحات القابلة للحجز.",
                NameEn: "View Schedulable Resources",
                NameAr: "عرض الموارد القابلة للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "create",
                DescriptionEn: "Create new schedulable resource records.",
                DescriptionAr: "إنشاء موارد جديدة قابلة للجدولة.",
                NameEn: "Create Schedulable Resource",
                NameAr: "إنشاء مورد قابل للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "update",
                DescriptionEn: "Modify existing schedulable resource details.",
                DescriptionAr: "تعديل تفاصيل المورد القابل للجدولة.",
                NameEn: "Update Schedulable Resource",
                NameAr: "تعديل مورد قابل للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "delete",
                DescriptionEn: "Delete a schedulable resource record.",
                DescriptionAr: "حذف مورد قابل للجدولة.",
                NameEn: "Delete Schedulable Resource",
                NameAr: "حذف مورد قابل للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            // ── Availability & Schedules ──
            new(
                Resource: "availability-calendars",
                Action: "view",
                DescriptionEn: "View operating calendars and weekly open hours.",
                DescriptionAr: "عرض تقاويم التشغيل وساعات العمل الأسبوعية.",
                NameEn: "View Availability Calendars",
                NameAr: "عرض تقاويم التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "availability-calendars",
                Action: "create",
                DescriptionEn: "Define weekly operating calendars and availability windows.",
                DescriptionAr: "تحديد تقويم العمل الأسبوعي وساعات التوفر.",
                NameEn: "Create Availability Calendar",
                NameAr: "إنشاء تقويم توفر",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "availability-calendars",
                Action: "update",
                DescriptionEn: "Modify existing availability calendar windows.",
                DescriptionAr: "تعديل نوافذ وساعات تقويم التوفر.",
                NameEn: "Update Availability Calendar",
                NameAr: "تعديل تقويم التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "view",
                DescriptionEn: "View holiday closures, seasonal overrides, and exceptions.",
                DescriptionAr: "عرض استثناءات العطلات والإغلاقات الموسمية.",
                NameEn: "View Availability Exceptions",
                NameAr: "عرض استثناءات التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "create",
                DescriptionEn: "Create dated availability exceptions and holiday closures.",
                DescriptionAr: "إنشاء استثناءات توفر مؤرخة وإغلاقات المناسبات.",
                NameEn: "Create Availability Exception",
                NameAr: "إنشاء استثناء توفر",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "update",
                DescriptionEn: "Modify existing availability exception records.",
                DescriptionAr: "تعديل سجل استثناء التوفر.",
                NameEn: "Update Availability Exception",
                NameAr: "تعديل استثناء التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "availability-search",
                Action: "view",
                DescriptionEn: "Query available slots across resources and dates.",
                DescriptionAr: "البحث في الفترات المتاحة عبر الموارد والتواريخ.",
                NameEn: "Search Slot Availability",
                NameAr: "البحث في الفترات المتاحة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            // ── Booking Lifecycle (Reservations, Holds, Check-in) ──
        ];
}

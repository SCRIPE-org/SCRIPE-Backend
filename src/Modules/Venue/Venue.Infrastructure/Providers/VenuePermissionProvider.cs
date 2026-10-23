using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>
/// Sovereign permission provider for the unified Venue module.
/// All permissions strictly require RequiredModule = "Venue", guaranteeing seamless
/// permission synchronization when a tenant subscribes to an edition enabling Venue.Enabled.
/// </summary>
public sealed class VenuePermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Venue";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Dashboard & Operations Overview ──
            new(
                Resource: "venue-dashboard",
                Action: "view",
                DescriptionEn: "Access the Venue operational dashboard and occupancy metrics.",
                DescriptionAr: "الوصول إلى لوحة التحكم التشغيلية للمنشأة ومؤشرات الإشغال.",
                NameEn: "View Venue Dashboard",
                NameAr: "عرض لوحة تحكم المنشآت",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "venue-attention",
                Action: "view",
                DescriptionEn: "View truthful, operationally-scoped Venue attention signals and urgent holds.",
                DescriptionAr: "عرض إشارات الانتباه التشغيلية للمنشأة وتنبيهات الحجوزات العاجلة.",
                NameEn: "View Venue Attention",
                NameAr: "عرض تنبيهات تشغيل المنشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "venue.scope",
                Action: "override",
                DescriptionEn: "Bypass Site, Facility and Resource data-scope filtering within current tenant.",
                DescriptionAr: "تجاوز تصفية نطاق البيانات للموقع والمنشأة والمورد داخل المستأجر الحالي.",
                NameEn: "Override Venue Operational Scope",
                NameAr: "تجاوز نطاق تشغيل المنشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "venue-reports",
                Action: "view",
                DescriptionEn: "Access venue reports and performance analytics.",
                DescriptionAr: "الوصول إلى تقارير المنشأة والتحليلات البيانية.",
                NameEn: "View Venue Reports",
                NameAr: "عرض تقارير المنشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),

            // ── VenueProfile Management ──
            new(
                Resource: "venue-profiles",
                Action: "view",
                DescriptionEn: "View venue profiles and organizational settings.",
                DescriptionAr: "عرض الملفات التعريفية للمنشأة وإعداداتها التنظيمية.",
                NameEn: "View Venue Profiles",
                NameAr: "عرض ملفات المنشآت",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "venue-profiles",
                Action: "create",
                DescriptionEn: "Create new venue profile records.",
                DescriptionAr: "إنشاء ملفات تعريفية جديدة للمنشآت.",
                NameEn: "Create Venue Profile",
                NameAr: "إنشاء ملف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "venue-profiles",
                Action: "update",
                DescriptionEn: "Modify existing venue profile details.",
                DescriptionAr: "تعديل تفاصيل ملف تعريف المنشأة.",
                NameEn: "Update Venue Profile",
                NameAr: "تعديل ملف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "venue-profiles",
                Action: "delete",
                DescriptionEn: "Delete a venue profile record.",
                DescriptionAr: "حذف ملف تعريف المنشأة.",
                NameEn: "Delete Venue Profile",
                NameAr: "حذف ملف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),

            // ── Facility Management ──
            new(
                Resource: "facilities",
                Action: "view",
                DescriptionEn: "View physical facilities, grounds, and courts.",
                DescriptionAr: "عرض المنشآت والملاعب والصالات الرياضية.",
                NameEn: "View Facilities",
                NameAr: "عرض المنشآت",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "facilities",
                Action: "create",
                DescriptionEn: "Create new facility records.",
                DescriptionAr: "إنشاء منشآت ومرافق جديدة.",
                NameEn: "Create Facility",
                NameAr: "إنشاء منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "facilities",
                Action: "update",
                DescriptionEn: "Modify existing facility details.",
                DescriptionAr: "تعديل تفاصيل المنشأة.",
                NameEn: "Update Facility",
                NameAr: "تعديل منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "facilities",
                Action: "delete",
                DescriptionEn: "Delete a facility record.",
                DescriptionAr: "حذف سجل المنشأة.",
                NameEn: "Delete Facility",
                NameAr: "حذف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),

            // ── Facility Resource Profiles & Schedulable Resources ──
            new(
                Resource: "facility-resource-profiles",
                Action: "view",
                DescriptionEn: "View facility resource profiles and court layouts.",
                DescriptionAr: "عرض ملفات تعريف موارد المنشأة وتخطيطات الملاعب.",
                NameEn: "View Resource Profiles",
                NameAr: "عرض ملفات تعريف الموارد",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "create",
                DescriptionEn: "Create new facility resource profiles.",
                DescriptionAr: "إنشاء ملفات تعريف موارد للمنشآت.",
                NameEn: "Create Resource Profile",
                NameAr: "إنشاء ملف تعريف مورد",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "update",
                DescriptionEn: "Modify existing facility resource profile details.",
                DescriptionAr: "تعديل تفاصيل ملف تعريف المورد.",
                NameEn: "Update Resource Profile",
                NameAr: "تعديل ملف تعريف مورد",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "facility-resource-profiles",
                Action: "delete",
                DescriptionEn: "Delete a facility resource profile record.",
                DescriptionAr: "حذف ملف تعريف المورد.",
                NameEn: "Delete Resource Profile",
                NameAr: "حذف ملف تعريف مورد",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "view",
                DescriptionEn: "View bookable resources, pitches, and equipment.",
                DescriptionAr: "عرض الموارد والملاعب القابلة للحجز.",
                NameEn: "View Schedulable Resources",
                NameAr: "عرض الموارد القابلة للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "create",
                DescriptionEn: "Create new schedulable resource records.",
                DescriptionAr: "إنشاء موارد جديدة قابلة للجدولة.",
                NameEn: "Create Schedulable Resource",
                NameAr: "إنشاء مورد قابل للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "update",
                DescriptionEn: "Modify existing schedulable resource details.",
                DescriptionAr: "تعديل تفاصيل المورد القابل للجدولة.",
                NameEn: "Update Schedulable Resource",
                NameAr: "تعديل مورد قابل للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "schedulable-resources",
                Action: "delete",
                DescriptionEn: "Delete a schedulable resource record.",
                DescriptionAr: "حذف مورد قابل للجدولة.",
                NameEn: "Delete Schedulable Resource",
                NameAr: "حذف مورد قابل للجدولة",
                Category: "Venue Management",
                RequiredModule: "Venue"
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
                RequiredModule: "Venue"
            ),
            new(
                Resource: "availability-calendars",
                Action: "create",
                DescriptionEn: "Define weekly operating calendars and availability windows.",
                DescriptionAr: "تحديد تقويم العمل الأسبوعي وساعات التوفر.",
                NameEn: "Create Availability Calendar",
                NameAr: "إنشاء تقويم توفر",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "availability-calendars",
                Action: "update",
                DescriptionEn: "Modify existing availability calendar windows.",
                DescriptionAr: "تعديل نوافذ وساعات تقويم التوفر.",
                NameEn: "Update Availability Calendar",
                NameAr: "تعديل تقويم التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "view",
                DescriptionEn: "View holiday closures, seasonal overrides, and exceptions.",
                DescriptionAr: "عرض استثناءات العطلات والإغلاقات الموسمية.",
                NameEn: "View Availability Exceptions",
                NameAr: "عرض استثناءات التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "create",
                DescriptionEn: "Create dated availability exceptions and holiday closures.",
                DescriptionAr: "إنشاء استثناءات توفر مؤرخة وإغلاقات المناسبات.",
                NameEn: "Create Availability Exception",
                NameAr: "إنشاء استثناء توفر",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "availability-exceptions",
                Action: "update",
                DescriptionEn: "Modify existing availability exception records.",
                DescriptionAr: "تعديل سجل استثناء التوفر.",
                NameEn: "Update Availability Exception",
                NameAr: "تعديل استثناء التوفر",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "availability-search",
                Action: "view",
                DescriptionEn: "Query available slots across courts and dates.",
                DescriptionAr: "البحث في الفترات المتاحة عبر الملاعب والتواريخ.",
                NameEn: "Search Slot Availability",
                NameAr: "البحث في الفترات المتاحة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),

            // ── Booking Lifecycle (Reservations, Holds, Check-in) ──
            new(
                Resource: "reservations",
                Action: "view",
                DescriptionEn: "View reservations and booking schedule.",
                DescriptionAr: "عرض الحجوزات وجدول الحجز اليومي.",
                NameEn: "View Reservations",
                NameAr: "عرض الحجوزات",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "create",
                DescriptionEn: "Create reservation booking drafts.",
                DescriptionAr: "إنشاء مسودات حجز للملاعب.",
                NameEn: "Create Reservation Draft",
                NameAr: "إنشاء مسودة حجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "update",
                DescriptionEn: "Update reservation details and custom fields.",
                DescriptionAr: "تعديل تفاصيل الحجز والحقول المخصصة.",
                NameEn: "Update Reservation",
                NameAr: "تعديل الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "confirm",
                DescriptionEn: "Confirm held reservations and process booking confirmation.",
                DescriptionAr: "تأكيد الحجوزات المؤقتة وتثبيت الحجز.",
                NameEn: "Confirm Reservation",
                NameAr: "تأكيد الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "check-in",
                DescriptionEn: "Check in players arriving at the court.",
                DescriptionAr: "تسجيل وصول اللاعبين في الملعب.",
                NameEn: "Check In Reservation",
                NameAr: "تسجيل الوصول للحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "complete",
                DescriptionEn: "Complete checked-in reservations and release court allocation.",
                DescriptionAr: "إكمال الحجز وإخلاء الملعب بعد انتهاء الوقت.",
                NameEn: "Complete Reservation",
                NameAr: "إكمال الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "cancel",
                DescriptionEn: "Cancel an active or pending reservation.",
                DescriptionAr: "إلغاء حجز نشط أو معلق.",
                NameEn: "Cancel Reservation",
                NameAr: "إلغاء الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "reschedule",
                DescriptionEn: "Reschedule reservation to another date or time slot.",
                DescriptionAr: "إعادة جدولة الحجز إلى موعد أو وقت آخر.",
                NameEn: "Reschedule Reservation",
                NameAr: "إعادة جدولة الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "no-show",
                DescriptionEn: "Mark player as no-show with reason.",
                DescriptionAr: "تسجيل حالة عدم حضور اللاعب مع ذكر السبب.",
                NameEn: "Mark Reservation No-show",
                NameAr: "تسجيل عدم الحضور",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "reservations",
                Action: "change-resource",
                DescriptionEn: "Move reservation to another court or pitch.",
                DescriptionAr: "نقل الحجز إلى ملعب أو صالة أخرى.",
                NameEn: "Change Reservation Resource",
                NameAr: "تغيير ملعب الحجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "booking-holds",
                Action: "create",
                DescriptionEn: "Create temporary atomic capacity hold on slot.",
                DescriptionAr: "حجز مؤقت ذري لفترة زمنية محددة.",
                NameEn: "Create Booking Hold",
                NameAr: "إنشاء حجز مؤقت",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "booking-holds",
                Action: "view",
                DescriptionEn: "View active booking holds and expiration timers.",
                DescriptionAr: "عرض الحجوزات المؤقتة النشطة ومؤقت انتهائها.",
                NameEn: "View Booking Holds",
                NameAr: "عرض الحجوزات المؤقتة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),

            // ── Operational Maintenance & Blackouts ──
            new(
                Resource: "blackouts",
                Action: "view",
                DescriptionEn: "View blackout periods and venue closures.",
                DescriptionAr: "عرض فترات الإغلاق الشامل للمنشأة.",
                NameEn: "View Blackouts",
                NameAr: "عرض فترات الإغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "blackouts",
                Action: "create",
                DescriptionEn: "Create blackout periods.",
                DescriptionAr: "إنشاء فترة إغلاق للمنشأة.",
                NameEn: "Create Blackout",
                NameAr: "إنشاء فترة إغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "blackouts",
                Action: "update",
                DescriptionEn: "Update blackout periods.",
                DescriptionAr: "تعديل فترة إغلاق للمنشأة.",
                NameEn: "Update Blackout",
                NameAr: "تعديل فترة إغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "blackouts",
                Action: "delete",
                DescriptionEn: "Delete blackout periods.",
                DescriptionAr: "حذف فترة إغلاق للمنشأة.",
                NameEn: "Delete Blackout",
                NameAr: "حذف فترة إغلاق",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "view",
                DescriptionEn: "View court maintenance schedules.",
                DescriptionAr: "عرض جداول صيانة الملاعب والمعدات.",
                NameEn: "View Maintenance Blocks",
                NameAr: "عرض فترات الصيانة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "create",
                DescriptionEn: "Schedule court maintenance windows.",
                DescriptionAr: "جدولة فترات صيانة للملاعب والصالات.",
                NameEn: "Create Maintenance Block",
                NameAr: "إنشاء فترة صيانة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "update",
                DescriptionEn: "Update court maintenance windows.",
                DescriptionAr: "تعديل فترات صيانة للملاعب والصالات.",
                NameEn: "Update Maintenance Block",
                NameAr: "تعديل فترة صيانة",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
            new(
                Resource: "maintenance-blocks",
                Action: "delete",
                DescriptionEn: "Delete court maintenance windows.",
                DescriptionAr: "حذف فترات صيانة للملاعب والصالات.",
                NameEn: "Delete Maintenance Block",
                NameAr: "حذف فترة صيانة",
                Category: "Venue Management",
                RequiredModule: "Venue"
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
                RequiredModule: "Venue"
            ),
            new(
                Resource: "booking-requests",
                Action: "create",
                DescriptionEn: "Submit new booking requests.",
                DescriptionAr: "تقديم طلبات حجز جديدة.",
                NameEn: "Create Booking Request",
                NameAr: "إنشاء طلب حجز",
                Category: "Venue Management",
                RequiredModule: "Venue"
            ),
        }.AsReadOnly();
}

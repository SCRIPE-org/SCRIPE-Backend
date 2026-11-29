using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>Modular permission group definitions for <see cref="VenuePermissionProvider"/>.</summary>
public sealed partial class VenuePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetFacilityPermissions() =>
        [
            // ── Dashboard & Operations Overview ──
            new(
                Resource: "venue-dashboard",
                Action: "view",
                DescriptionEn: "Access the Venue operational dashboard and occupancy metrics.",
                DescriptionAr: "الوصول إلى لوحة التحكم التشغيلية للمنشأة ومؤشرات الإشغال.",
                NameEn: "View Venue Dashboard",
                NameAr: "عرض لوحة تحكم المنشآت",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "venue-attention",
                Action: "view",
                DescriptionEn: "View truthful, operationally-scoped Venue attention signals and urgent holds.",
                DescriptionAr: "عرض إشارات الانتباه التشغيلية للمنشأة وتنبيهات الحجوزات العاجلة.",
                NameEn: "View Venue Attention",
                NameAr: "عرض تنبيهات تشغيل المنشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "venue.scope",
                Action: "override",
                DescriptionEn: "Bypass Site, Facility and Resource data-scope filtering within current tenant.",
                DescriptionAr: "تجاوز تصفية نطاق البيانات للموقع والمنشأة والمورد داخل المستأجر الحالي.",
                NameEn: "Override Venue Operational Scope",
                NameAr: "تجاوز نطاق تشغيل المنشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "venue-reports",
                Action: "view",
                DescriptionEn: "Access venue reports and performance analytics.",
                DescriptionAr: "الوصول إلى تقارير المنشأة والتحليلات البيانية.",
                NameEn: "View Venue Reports",
                NameAr: "عرض تقارير المنشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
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
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "venue-profiles",
                Action: "create",
                DescriptionEn: "Create new venue profile records.",
                DescriptionAr: "إنشاء ملفات تعريفية جديدة للمنشآت.",
                NameEn: "Create Venue Profile",
                NameAr: "إنشاء ملف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "venue-profiles",
                Action: "update",
                DescriptionEn: "Modify existing venue profile details.",
                DescriptionAr: "تعديل تفاصيل ملف تعريف المنشأة.",
                NameEn: "Update Venue Profile",
                NameAr: "تعديل ملف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "venue-profiles",
                Action: "delete",
                DescriptionEn: "Delete a venue profile record.",
                DescriptionAr: "حذف ملف تعريف المنشأة.",
                NameEn: "Delete Venue Profile",
                NameAr: "حذف ملف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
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
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "facilities",
                Action: "create",
                DescriptionEn: "Create new facility records.",
                DescriptionAr: "إنشاء منشآت ومرافق جديدة.",
                NameEn: "Create Facility",
                NameAr: "إنشاء منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "facilities",
                Action: "update",
                DescriptionEn: "Modify existing facility details.",
                DescriptionAr: "تعديل تفاصيل المنشأة.",
                NameEn: "Update Facility",
                NameAr: "تعديل منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
            new(
                Resource: "facilities",
                Action: "delete",
                DescriptionEn: "Delete a facility record.",
                DescriptionAr: "حذف سجل المنشأة.",
                NameEn: "Delete Facility",
                NameAr: "حذف منشأة",
                Category: "Venue Management",
                RequiredModule: "Venue",
                RequiredFeature: "Venue.Enabled"
            ),
        ];
}

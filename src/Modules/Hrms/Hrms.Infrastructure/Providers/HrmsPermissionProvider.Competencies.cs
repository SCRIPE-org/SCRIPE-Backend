using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Represents the HrmsPermissionProvider type.
/// </summary>
public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Retrieves permission definitions governing staff professional competencies, qualifications, credentials, and scheduling availability.
    /// </summary>
    /// <returns>A collection of permission definitions covering competencies, qualifications, certifications, and availability windows.</returns>
    private static IEnumerable<PermissionDefinition> GetCompetencyAndAvailabilityPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Staff Competencies ──
            new(
                Resource: "staff-competencies",
                Action: "view",
                DescriptionEn: "View Staff Competencies records and their information.",
                DescriptionAr: "عرض سجلات كفاءات الموظفين ومعلوماتها.",
                NameEn: "View Staff Competencies",
                NameAr: "عرض كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-competencies",
                Action: "create",
                DescriptionEn: "Create new Staff Competencies records.",
                DescriptionAr: "إنشاء سجلات كفاءات الموظفين جديدة.",
                NameEn: "Create Staff Competencies",
                NameAr: "إنشاء كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-competencies",
                Action: "update",
                DescriptionEn: "Update existing Staff Competencies records.",
                DescriptionAr: "تعديل سجلات كفاءات الموظفين الحالية.",
                NameEn: "Update Staff Competencies",
                NameAr: "تعديل كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-competencies",
                Action: "delete",
                DescriptionEn: "Delete Staff Competencies records (soft delete).",
                DescriptionAr: "حذف سجلات كفاءات الموظفين (حذف مؤقت).",
                NameEn: "Delete Staff Competencies",
                NameAr: "حذف كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            // ── Qualifications ──
            new(
                Resource: "qualifications",
                Action: "view",
                DescriptionEn: "View Qualifications records and their information.",
                DescriptionAr: "عرض سجلات المؤهلات ومعلوماتها.",
                NameEn: "View Qualifications",
                NameAr: "عرض المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "qualifications",
                Action: "create",
                DescriptionEn: "Create new Qualifications records.",
                DescriptionAr: "إنشاء سجلات المؤهلات جديدة.",
                NameEn: "Create Qualifications",
                NameAr: "إنشاء المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "qualifications",
                Action: "update",
                DescriptionEn: "Update existing Qualifications records.",
                DescriptionAr: "تعديل سجلات المؤهلات الحالية.",
                NameEn: "Update Qualifications",
                NameAr: "تعديل المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "qualifications",
                Action: "delete",
                DescriptionEn: "Delete Qualifications records (soft delete).",
                DescriptionAr: "حذف سجلات المؤهلات (حذف مؤقت).",
                NameEn: "Delete Qualifications",
                NameAr: "حذف المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            // ── Certifications ──
            new(
                Resource: "certifications",
                Action: "view",
                DescriptionEn: "View Certifications records and their information.",
                DescriptionAr: "عرض سجلات الشهادات ومعلوماتها.",
                NameEn: "View Certifications",
                NameAr: "عرض الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "certifications",
                Action: "create",
                DescriptionEn: "Create new Certifications records.",
                DescriptionAr: "إنشاء سجلات الشهادات جديدة.",
                NameEn: "Create Certifications",
                NameAr: "إنشاء الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "certifications",
                Action: "update",
                DescriptionEn: "Update existing Certifications records.",
                DescriptionAr: "تعديل سجلات الشهادات الحالية.",
                NameEn: "Update Certifications",
                NameAr: "تعديل الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "certifications",
                Action: "delete",
                DescriptionEn: "Delete Certifications records (soft delete).",
                DescriptionAr: "حذف سجلات الشهادات (حذف مؤقت).",
                NameEn: "Delete Certifications",
                NameAr: "حذف الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            // ── Staff Availabilities ──
            new(
                Resource: "staff-availabilities",
                Action: "view",
                DescriptionEn: "View Staff Availabilities records and their information.",
                DescriptionAr: "عرض سجلات أوقات توفر الموظفين ومعلوماتها.",
                NameEn: "View Staff Availabilities",
                NameAr: "عرض أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "create",
                DescriptionEn: "Create new Staff Availabilities records.",
                DescriptionAr: "إنشاء سجلات أوقات توفر الموظفين جديدة.",
                NameEn: "Create Staff Availabilities",
                NameAr: "إنشاء أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "update",
                DescriptionEn: "Update existing Staff Availabilities records.",
                DescriptionAr: "تعديل سجلات أوقات توفر الموظفين الحالية.",
                NameEn: "Update Staff Availabilities",
                NameAr: "تعديل أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "delete",
                DescriptionEn: "Delete Staff Availabilities records (soft delete).",
                DescriptionAr: "حذف سجلات أوقات توفر الموظفين (حذف مؤقت).",
                NameEn: "Delete Staff Availabilities",
                NameAr: "حذف أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };
}

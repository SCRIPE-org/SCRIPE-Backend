using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Hrms module permission provider.
///
/// Owns all CRUD permissions for the HRMS staff aggregates (StaffMember,
/// EmploymentRecord, StaffAssignment, StaffCompetency, Qualification,
/// Certification, StaffAvailability) and supplies them to the global
/// PermissionSeeder via the IModulePermissionProvider DI pattern.
///
/// ARCHITECTURE: Zero dependency on Identity's PermissionSeeder.cs.
/// The DatabaseSeeder discovers all providers at startup via
///   GetServices&lt;IModulePermissionProvider&gt;()
///
/// OWNED RESOURCES: staff-members, employment-records, staff-assignments,
/// staff-competencies, qualifications, certifications, staff-availabilities.
/// Resource keys match the HrmsMenuProvider Resource values for frontend/backend parity.
/// </summary>
public sealed class HrmsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Hrms";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Staff Members ──
            new(
                Resource: "staff-members",
                Action: "view",
                DescriptionEn: "View Staff Members records and their information.",
                DescriptionAr: "عرض سجلات الموظفون ومعلوماتها.",
                NameEn: "View Staff Members",
                NameAr: "عرض الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-members",
                Action: "create",
                DescriptionEn: "Create new Staff Members records.",
                DescriptionAr: "إنشاء سجلات الموظفون جديدة.",
                NameEn: "Create Staff Members",
                NameAr: "إنشاء الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-members",
                Action: "update",
                DescriptionEn: "Update existing Staff Members records.",
                DescriptionAr: "تعديل سجلات الموظفون الحالية.",
                NameEn: "Update Staff Members",
                NameAr: "تعديل الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-members",
                Action: "delete",
                DescriptionEn: "Delete Staff Members records (soft delete).",
                DescriptionAr: "حذف سجلات الموظفون (حذف مؤقت).",
                NameEn: "Delete Staff Members",
                NameAr: "حذف الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // ── Employment Records ──
            new(
                Resource: "employment-records",
                Action: "view",
                DescriptionEn: "View Employment Records records and their information.",
                DescriptionAr: "عرض سجلات سجلات التوظيف ومعلوماتها.",
                NameEn: "View Employment Records",
                NameAr: "عرض سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "employment-records",
                Action: "create",
                DescriptionEn: "Create new Employment Records records.",
                DescriptionAr: "إنشاء سجلات سجلات التوظيف جديدة.",
                NameEn: "Create Employment Records",
                NameAr: "إنشاء سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "employment-records",
                Action: "update",
                DescriptionEn: "Update existing Employment Records records.",
                DescriptionAr: "تعديل سجلات سجلات التوظيف الحالية.",
                NameEn: "Update Employment Records",
                NameAr: "تعديل سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "employment-records",
                Action: "delete",
                DescriptionEn: "Delete Employment Records records (soft delete).",
                DescriptionAr: "حذف سجلات سجلات التوظيف (حذف مؤقت).",
                NameEn: "Delete Employment Records",
                NameAr: "حذف سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // ── Staff Assignments ──
            new(
                Resource: "staff-assignments",
                Action: "view",
                DescriptionEn: "View Staff Assignments records and their information.",
                DescriptionAr: "عرض سجلات تكليفات الموظفين ومعلوماتها.",
                NameEn: "View Staff Assignments",
                NameAr: "عرض تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-assignments",
                Action: "create",
                DescriptionEn: "Create new Staff Assignments records.",
                DescriptionAr: "إنشاء سجلات تكليفات الموظفين جديدة.",
                NameEn: "Create Staff Assignments",
                NameAr: "إنشاء تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-assignments",
                Action: "update",
                DescriptionEn: "Update existing Staff Assignments records.",
                DescriptionAr: "تعديل سجلات تكليفات الموظفين الحالية.",
                NameEn: "Update Staff Assignments",
                NameAr: "تعديل تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-assignments",
                Action: "delete",
                DescriptionEn: "Delete Staff Assignments records (soft delete).",
                DescriptionAr: "حذف سجلات تكليفات الموظفين (حذف مؤقت).",
                NameEn: "Delete Staff Assignments",
                NameAr: "حذف تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),

            // ── Staff Competencies ──
            new(
                Resource: "staff-competencies",
                Action: "view",
                DescriptionEn: "View Staff Competencies records and their information.",
                DescriptionAr: "عرض سجلات كفاءات الموظفين ومعلوماتها.",
                NameEn: "View Staff Competencies",
                NameAr: "عرض كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-competencies",
                Action: "create",
                DescriptionEn: "Create new Staff Competencies records.",
                DescriptionAr: "إنشاء سجلات كفاءات الموظفين جديدة.",
                NameEn: "Create Staff Competencies",
                NameAr: "إنشاء كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-competencies",
                Action: "update",
                DescriptionEn: "Update existing Staff Competencies records.",
                DescriptionAr: "تعديل سجلات كفاءات الموظفين الحالية.",
                NameEn: "Update Staff Competencies",
                NameAr: "تعديل كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-competencies",
                Action: "delete",
                DescriptionEn: "Delete Staff Competencies records (soft delete).",
                DescriptionAr: "حذف سجلات كفاءات الموظفين (حذف مؤقت).",
                NameEn: "Delete Staff Competencies",
                NameAr: "حذف كفاءات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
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
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "qualifications",
                Action: "create",
                DescriptionEn: "Create new Qualifications records.",
                DescriptionAr: "إنشاء سجلات المؤهلات جديدة.",
                NameEn: "Create Qualifications",
                NameAr: "إنشاء المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "qualifications",
                Action: "update",
                DescriptionEn: "Update existing Qualifications records.",
                DescriptionAr: "تعديل سجلات المؤهلات الحالية.",
                NameEn: "Update Qualifications",
                NameAr: "تعديل المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "qualifications",
                Action: "delete",
                DescriptionEn: "Delete Qualifications records (soft delete).",
                DescriptionAr: "حذف سجلات المؤهلات (حذف مؤقت).",
                NameEn: "Delete Qualifications",
                NameAr: "حذف المؤهلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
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
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "certifications",
                Action: "create",
                DescriptionEn: "Create new Certifications records.",
                DescriptionAr: "إنشاء سجلات الشهادات جديدة.",
                NameEn: "Create Certifications",
                NameAr: "إنشاء الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "certifications",
                Action: "update",
                DescriptionEn: "Update existing Certifications records.",
                DescriptionAr: "تعديل سجلات الشهادات الحالية.",
                NameEn: "Update Certifications",
                NameAr: "تعديل الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "certifications",
                Action: "delete",
                DescriptionEn: "Delete Certifications records (soft delete).",
                DescriptionAr: "حذف سجلات الشهادات (حذف مؤقت).",
                NameEn: "Delete Certifications",
                NameAr: "حذف الشهادات",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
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
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "create",
                DescriptionEn: "Create new Staff Availabilities records.",
                DescriptionAr: "إنشاء سجلات أوقات توفر الموظفين جديدة.",
                NameEn: "Create Staff Availabilities",
                NameAr: "إنشاء أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "update",
                DescriptionEn: "Update existing Staff Availabilities records.",
                DescriptionAr: "تعديل سجلات أوقات توفر الموظفين الحالية.",
                NameEn: "Update Staff Availabilities",
                NameAr: "تعديل أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            ),
            new(
                Resource: "staff-availabilities",
                Action: "delete",
                DescriptionEn: "Delete Staff Availabilities records (soft delete).",
                DescriptionAr: "حذف سجلات أوقات توفر الموظفين (حذف مؤقت).",
                NameEn: "Delete Staff Availabilities",
                NameAr: "حذف أوقات توفر الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms"
            )
        }.AsReadOnly();
}

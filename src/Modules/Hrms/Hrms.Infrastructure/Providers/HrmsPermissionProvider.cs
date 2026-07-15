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

    private static readonly (string Resource, string NameEn, string NameAr)[] Resources =
    [
        ("staff-members", "Staff Members", "الموظفون"),
        ("employment-records", "Employment Records", "سجلات التوظيف"),
        ("staff-assignments", "Staff Assignments", "تكليفات الموظفين"),
        ("staff-competencies", "Staff Competencies", "كفاءات الموظفين"),
        ("qualifications", "Qualifications", "المؤهلات"),
        ("certifications", "Certifications", "الشهادات"),
        ("staff-availabilities", "Staff Availabilities", "أوقات توفر الموظفين"),
    ];

    private static readonly (
        string Action,
        string NameEnPrefix,
        string NameArPrefix,
        string DescEnTemplate,
        string DescArTemplate
    )[] Actions =
    [
        (
            "view",
            "View",
            "عرض",
            "View {0} records and their information.",
            "عرض سجلات {0} ومعلوماتها."
        ),
        ("create", "Create", "إنشاء", "Create new {0} records.", "إنشاء سجلات {0} جديدة."),
        ("update", "Update", "تعديل", "Update existing {0} records.", "تعديل سجلات {0} الحالية."),
        (
            "delete",
            "Delete",
            "حذف",
            "Delete {0} records (soft delete).",
            "حذف سجلات {0} (حذف مؤقت)."
        ),
    ];

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        Resources
            .SelectMany(r =>
                Actions.Select(a => new PermissionDefinition(
                    Resource: r.Resource,
                    Action: a.Action,
                    DescriptionEn: string.Format(a.DescEnTemplate, r.NameEn),
                    DescriptionAr: string.Format(a.DescArTemplate, r.NameAr),
                    NameEn: $"{a.NameEnPrefix} {r.NameEn}",
                    NameAr: $"{a.NameArPrefix} {r.NameAr}",
                    Category: "HRMS Management",
                    RequiredModule: "Hrms"
                ))
            )
            .ToList();
}

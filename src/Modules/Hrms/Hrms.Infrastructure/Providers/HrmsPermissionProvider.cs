using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Defines and registers access control permissions for the HRMS module.
/// </summary>
/// <remarks>
/// Owns permission definitions for staff profiles, employment agreements, department assignments,
/// competencies, professional credentials, and scheduled availability windows.
/// Discovered at application startup via <see cref="IModulePermissionProvider"/> for automatic database seeding.
/// </remarks>
/// <summary>
/// Represents the HrmsPermissionProvider type.
/// </summary>
public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    /// <summary>
    /// Gets the unique logical module name associated with these permissions.
    /// </summary>
    public string ModuleName => "Hrms";

    /// <summary>
    /// Returns the complete list of permission definitions owned by the HRMS module.
    /// </summary>
    /// <returns>A read-only list containing all staff and professional qualification permission definitions.</returns>
    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        var permissions = new List<PermissionDefinition>();
        permissions.AddRange(GetStaffCorePermissions());
        permissions.AddRange(GetCompetencyAndAvailabilityPermissions());
        return permissions.AsReadOnly();
    }

    /// <summary>
    /// Retrieves permission definitions governing staff member identities, employment records, and departmental assignments.
    /// </summary>
    /// <returns>A collection of permission definitions covering core staff records, contracts, and assignments.</returns>
    private static IEnumerable<PermissionDefinition> GetStaffCorePermissions() =>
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
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-members",
                Action: "create",
                DescriptionEn: "Create new Staff Members records.",
                DescriptionAr: "إنشاء سجلات الموظفون جديدة.",
                NameEn: "Create Staff Members",
                NameAr: "إنشاء الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-members",
                Action: "update",
                DescriptionEn: "Update existing Staff Members records.",
                DescriptionAr: "تعديل سجلات الموظفون الحالية.",
                NameEn: "Update Staff Members",
                NameAr: "تعديل الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-members",
                Action: "delete",
                DescriptionEn: "Delete Staff Members records (soft delete).",
                DescriptionAr: "حذف سجلات الموظفون (حذف مؤقت).",
                NameEn: "Delete Staff Members",
                NameAr: "حذف الموظفون",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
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
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employment-records",
                Action: "create",
                DescriptionEn: "Create new Employment Records records.",
                DescriptionAr: "إنشاء سجلات سجلات التوظيف جديدة.",
                NameEn: "Create Employment Records",
                NameAr: "إنشاء سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employment-records",
                Action: "update",
                DescriptionEn: "Update existing Employment Records records.",
                DescriptionAr: "تعديل سجلات سجلات التوظيف الحالية.",
                NameEn: "Update Employment Records",
                NameAr: "تعديل سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employment-records",
                Action: "delete",
                DescriptionEn: "Delete Employment Records records (soft delete).",
                DescriptionAr: "حذف سجلات سجلات التوظيف (حذف مؤقت).",
                NameEn: "Delete Employment Records",
                NameAr: "حذف سجلات التوظيف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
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
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-assignments",
                Action: "create",
                DescriptionEn: "Create new Staff Assignments records.",
                DescriptionAr: "إنشاء سجلات تكليفات الموظفين جديدة.",
                NameEn: "Create Staff Assignments",
                NameAr: "إنشاء تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-assignments",
                Action: "update",
                DescriptionEn: "Update existing Staff Assignments records.",
                DescriptionAr: "تعديل سجلات تكليفات الموظفين الحالية.",
                NameEn: "Update Staff Assignments",
                NameAr: "تعديل تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "staff-assignments",
                Action: "delete",
                DescriptionEn: "Delete Staff Assignments records (soft delete).",
                DescriptionAr: "حذف سجلات تكليفات الموظفين (حذف مؤقت).",
                NameEn: "Delete Staff Assignments",
                NameAr: "حذف تكليفات الموظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };
}

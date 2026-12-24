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
        permissions.AddRange(GetCompensationAndOverviewPermissions());
        permissions.AddRange(GetOrganizationAndJobPermissions());
        permissions.AddRange(GetContractAndDocumentPermissions());
        permissions.AddRange(GetScheduleAndAttendancePermissions());
        permissions.AddRange(GetLeaveAndHolidayPermissions());
        permissions.AddRange(GetRecruitmentPermissions());
        permissions.AddRange(GetContractingPermissions());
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
                DescriptionAr: "عرض سجلات التوظيف ومعلوماتها.",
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
                DescriptionAr: "إنشاء سجلات التوظيف جديدة.",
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
                DescriptionAr: "تعديل سجلات التوظيف الحالية.",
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
                DescriptionAr: "حذف سجلات التوظيف (حذف مؤقت).",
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

    private static IEnumerable<PermissionDefinition> GetCompensationAndOverviewPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Compensation Baseline ──
            new(
                Resource: "compensation",
                Action: "view",
                DescriptionEn: "View employee base compensation and salary history.",
                DescriptionAr: "عرض الأجور الأساسية وتاريخ الرواتب للموظفين.",
                NameEn: "View Compensation",
                NameAr: "عرض الأجور والتعويضات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "compensation",
                Action: "manage",
                DescriptionEn: "Register, update, and manage employee base compensation.",
                DescriptionAr: "تسجيل وتعديل وإدارة الأجور الأساسية للموظفين.",
                NameEn: "Manage Compensation",
                NameAr: "إدارة الأجور والتعويضات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            // ── Compensation Components ──
            new(
                Resource: "compensation-components",
                Action: "view",
                DescriptionEn: "View allowances, bonuses, commissions, and recorded deductions.",
                DescriptionAr: "عرض البدلات والمكافآت والعمولات والاستقطاعات المسجلة.",
                NameEn: "View Compensation Components",
                NameAr: "عرض بنود ومكونات الأجور",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "compensation-components",
                Action: "manage",
                DescriptionEn: "Create, update, and cancel employee compensation components.",
                DescriptionAr: "إنشاء وتعديل وإلغاء بنود ومكونات الأجور للموظفين.",
                NameEn: "Manage Compensation Components",
                NameAr: "إدارة بنود ومكونات الأجور",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            // ── HR Overview & Reports ──
            new(
                Resource: "hrms-overview",
                Action: "view",
                DescriptionEn: "View HR overview executive dashboard and attention items.",
                DescriptionAr: "عرض لوحة القيادة التنفيذية للموارد البشرية وبنود المتابعة.",
                NameEn: "View HR Overview",
                NameAr: "عرض لوحة الموارد البشرية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "hrms-reports",
                Action: "view",
                DescriptionEn: "View and export operational HR reports.",
                DescriptionAr: "عرض وتصدير تقارير الموارد البشرية التشغيلية.",
                NameEn: "View HR Reports",
                NameAr: "عرض تقارير الموارد البشرية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            // ── Payroll & Gross Earnings ──
            new(
                Resource: "payroll",
                Action: "view",
                DescriptionEn: "View payroll periods, runs, and calculation summaries.",
                DescriptionAr: "عرض فترات ومسيرات الرواتب وملخصات الحسابات.",
                NameEn: "View Payroll",
                NameAr: "عرض الرواتب",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "payroll",
                Action: "calculate",
                DescriptionEn: "Create payroll periods, generate draft runs, and recalculate earnings.",
                DescriptionAr: "إنشاء فترات الرواتب وتوليد المسيرات المبدئية وإعادة احتساب الأجور.",
                NameEn: "Calculate Payroll",
                NameAr: "احتساب الرواتب",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "payroll",
                Action: "view-sensitive",
                DescriptionEn: "View unredacted employee compensation, gross earnings, and line item amounts.",
                DescriptionAr: "عرض الأجور وإجمالي المستحقات وقيم البنود التفصيلية للموظفين دون حجب.",
                NameEn: "View Sensitive Payroll",
                NameAr: "عرض تفاصيل الرواتب الحساسة",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "payroll",
                Action: "approve",
                DescriptionEn: "Approve and finalize immutable payroll runs and payslips.",
                DescriptionAr: "اعتماد وتثبيت مسيرات الرواتب النهائية وقسائم الرواتب.",
                NameEn: "Approve Payroll",
                NameAr: "اعتماد الرواتب",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };
}

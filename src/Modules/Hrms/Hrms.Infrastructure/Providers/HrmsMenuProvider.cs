using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

/// <summary>
/// Hrms module menu provider.
///
/// Declares an isolated workspace for HRMS in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "hrms"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class HrmsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Hrms";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "hrms",
            NameEn: "Staff Management",
            NameAr: "إدارة الموارد البشرية",
            Icon: "Users",
            SortOrder: 10,
            ColorHue: 179,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Hrms.Access",
            HomeRoute: "/hrms"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Staff Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "hrms-group",
                NameEn: "Staff Management",
                NameAr: "إدارة الموارد البشرية",
                Icon: "Users",
                SortOrder: 1,
                FeatureFlag: "Hrms.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "hrms-overview",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/hrms",
                        Icon: "LayoutDashboard",
                        SortOrder: 1,
                        Resource: "hrms-overview"
                    ),
                    new(
                        Slug: "hrms-recruitment",
                        NameEn: "Recruitment & Interviews",
                        NameAr: "التوظيف والمقابلات",
                        Route: "/hrms/recruitment",
                        Icon: "UserPlus",
                        SortOrder: 2,
                        Resource: "candidates"
                    ),
                    new(
                        Slug: "staff-members",
                        NameEn: "Staff Members",
                        NameAr: "الموظفون",
                        Route: "/hrms/employees",
                        Icon: "UserCircle",
                        SortOrder: 3,
                        Resource: "staff-members"
                    ),
                    new(
                        Slug: "employment-records",
                        NameEn: "Employment Records",
                        NameAr: "سجلات التوظيف",
                        Route: "/hrms/employment-records",
                        Icon: "FileText",
                        SortOrder: 4,
                        Resource: "employment-records"
                    ),
                    new(
                        Slug: "staff-assignments",
                        NameEn: "Staff Assignments",
                        NameAr: "تكليفات الموظفين",
                        Route: "/hrms/staff-assignments",
                        Icon: "ClipboardList",
                        SortOrder: 5,
                        Resource: "staff-assignments"
                    ),
                    new(
                        Slug: "staff-competencies",
                        NameEn: "Staff Competencies",
                        NameAr: "كفاءات الموظفين",
                        Route: "/hrms/staff-competencies",
                        Icon: "Award",
                        SortOrder: 6,
                        Resource: "staff-competencies"
                    ),
                    new(
                        Slug: "qualifications",
                        NameEn: "Qualifications",
                        NameAr: "المؤهلات",
                        Route: "/hrms/qualifications",
                        Icon: "GraduationCap",
                        SortOrder: 7,
                        Resource: "qualifications"
                    ),
                    new(
                        Slug: "certifications",
                        NameEn: "Certifications",
                        NameAr: "الشهادات",
                        Route: "/hrms/certifications",
                        Icon: "BadgeCheck",
                        SortOrder: 8,
                        Resource: "certifications"
                    ),
                    new(
                        Slug: "staff-availabilities",
                        NameEn: "Staff Availability",
                        NameAr: "توفر الموظفين",
                        Route: "/hrms/staff-availabilities",
                        Icon: "Calendar",
                        SortOrder: 9,
                        Resource: "staff-availabilities"
                    ),
                    new(
                        Slug: "job-positions",
                        NameEn: "Job Positions",
                        NameAr: "الوظائف",
                        Route: "/hrms/job-positions",
                        Icon: "Briefcase",
                        SortOrder: 10,
                        Resource: "job-definitions"
                    ),
                    new(
                        Slug: "job-grades",
                        NameEn: "Job Grades",
                        NameAr: "الدرجات الوظيفية",
                        Route: "/hrms/job-grades",
                        Icon: "Layers",
                        SortOrder: 11,
                        Resource: "job-grades"
                    ),
                    new(
                        Slug: "payroll",
                        NameEn: "Payroll",
                        NameAr: "الرواتب والأجور",
                        Route: "/hrms/payroll",
                        Icon: "CreditCard",
                        SortOrder: 12,
                        Resource: "payroll"
                    ),
                    new(
                        Slug: "work-schedules",
                        NameEn: "Work Schedules",
                        NameAr: "جداول العمل",
                        Route: "/hrms/work-schedules",
                        Icon: "CalendarClock",
                        SortOrder: 13,
                        Resource: "work-schedules"
                    ),
                    new(
                        Slug: "shift-templates",
                        NameEn: "Shift Templates",
                        NameAr: "قوالب الورديات",
                        Route: "/hrms/shift-templates",
                        Icon: "Clock",
                        SortOrder: 14,
                        Resource: "shift-templates"
                    ),
                    new(
                        Slug: "attendance",
                        NameEn: "Attendance",
                        NameAr: "الحضور والانصراف",
                        Route: "/hrms/attendance",
                        Icon: "UserCheck",
                        SortOrder: 15,
                        Resource: "attendance-records"
                    ),
                    new(
                        Slug: "leaves",
                        NameEn: "Leaves & Holidays",
                        NameAr: "الإجازات والعطلات",
                        Route: "/hrms/leaves",
                        Icon: "CalendarOff",
                        SortOrder: 16,
                        Resource: "leave-requests"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}

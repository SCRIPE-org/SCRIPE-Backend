using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetOrganizationAndJobPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Job Grades ──
            new(
                Resource: "job-grades",
                Action: "view",
                DescriptionEn: "View Job Grades records and their salary scale bands.",
                DescriptionAr: "عرض سجلات الدرجات الوظيفية ونطاقاتها المالية.",
                NameEn: "View Job Grades",
                NameAr: "عرض الدرجات الوظيفية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "job-grades",
                Action: "create",
                DescriptionEn: "Create new Job Grades records.",
                DescriptionAr: "إنشاء سجلات درجات وظيفية جديدة.",
                NameEn: "Create Job Grades",
                NameAr: "إنشاء الدرجات الوظيفية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "job-grades",
                Action: "update",
                DescriptionEn: "Update existing Job Grades records.",
                DescriptionAr: "تعديل سجلات الدرجات الوظيفية الحالية.",
                NameEn: "Update Job Grades",
                NameAr: "تعديل الدرجات الوظيفية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "job-grades",
                Action: "delete",
                DescriptionEn: "Delete Job Grades records (soft delete).",
                DescriptionAr: "حذف سجلات الدرجات الوظيفية (حذف مؤقت).",
                NameEn: "Delete Job Grades",
                NameAr: "حذف الدرجات الوظيفية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Job Definitions ──
            new(
                Resource: "job-definitions",
                Action: "view",
                DescriptionEn: "View Job Definitions records and their job titles.",
                DescriptionAr: "عرض سجلات مسميات الوظائف وتوصيفاتها.",
                NameEn: "View Job Definitions",
                NameAr: "عرض مسميات الوظائف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "job-definitions",
                Action: "create",
                DescriptionEn: "Create new Job Definitions records.",
                DescriptionAr: "إنشاء سجلات مسميات وظائف جديدة.",
                NameEn: "Create Job Definitions",
                NameAr: "إنشاء مسميات الوظائف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "job-definitions",
                Action: "update",
                DescriptionEn: "Update existing Job Definitions records.",
                DescriptionAr: "تعديل سجلات مسميات الوظائف الحالية.",
                NameEn: "Update Job Definitions",
                NameAr: "تعديل مسميات الوظائف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "job-definitions",
                Action: "delete",
                DescriptionEn: "Delete Job Definitions records (soft delete).",
                DescriptionAr: "حذف سجلات مسميات الوظائف (حذف مؤقت).",
                NameEn: "Delete Job Definitions",
                NameAr: "حذف مسميات الوظائف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };

    private static IEnumerable<PermissionDefinition> GetContractAndDocumentPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Employment Contracts ──
            new(
                Resource: "employment-contracts",
                Action: "view",
                DescriptionEn: "View Employment Contracts records and contract terms.",
                DescriptionAr: "عرض سجلات عقود العمل وشروط التعاقد.",
                NameEn: "View Employment Contracts",
                NameAr: "عرض عقود العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employment-contracts",
                Action: "create",
                DescriptionEn: "Create new Employment Contracts records.",
                DescriptionAr: "إنشاء سجلات عقود عمل جديدة.",
                NameEn: "Create Employment Contracts",
                NameAr: "إنشاء عقود العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employment-contracts",
                Action: "update",
                DescriptionEn: "Update and renew existing Employment Contracts records.",
                DescriptionAr: "تعديل وتجديد سجلات عقود العمل الحالية.",
                NameEn: "Update Employment Contracts",
                NameAr: "تعديل عقود العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employment-contracts",
                Action: "view-salary",
                DescriptionEn: "View sensitive compensation and base salary terms on employment contracts.",
                DescriptionAr: "عرض البيانات المالية الحساسة والراتب الأساسي في عقود العمل.",
                NameEn: "View Contract Salary Terms",
                NameAr: "عرض الراتب في عقود العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Personal Records ──
            new(
                Resource: "personal-records",
                Action: "view",
                DescriptionEn: "View employee personal details, national ID, and emergency contacts.",
                DescriptionAr: "عرض البيانات الشخصية للموظف والرقم القومي وبيانات الطوارئ.",
                NameEn: "View Personal Records",
                NameAr: "عرض السجلات الشخصية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "personal-records",
                Action: "view-sensitive",
                DescriptionEn: "View sensitive employee national ID, passport, and medical/banking personal fields.",
                DescriptionAr: "عرض الحقول الشخصية الحساسة مثل الرقم القومي وجواز السفر والبيانات البنكية.",
                NameEn: "View Sensitive Personal Records",
                NameAr: "عرض البيانات الشخصية الحساسة",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "personal-records",
                Action: "update",
                DescriptionEn: "Update employee personal details and identification records.",
                DescriptionAr: "تحديث البيانات الشخصية وسجلات إثبات الهوية للموظف.",
                NameEn: "Update Personal Records",
                NameAr: "تعديل السجلات الشخصية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Employee Documents ──
            new(
                Resource: "employee-documents",
                Action: "view",
                DescriptionEn: "View employee documents, contracts, and uploaded attachments.",
                DescriptionAr: "عرض مستندات الموظف والعقود والمرفقات المحملة.",
                NameEn: "View Employee Documents",
                NameAr: "عرض مستندات الموظف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employee-documents",
                Action: "view-confidential",
                DescriptionEn: "View and download confidential employee documents marked as restricted.",
                DescriptionAr: "عرض وتحميل مستندات الموظف السرية والمقيدة.",
                NameEn: "View Confidential Employee Documents",
                NameAr: "عرض مستندات الموظف السرية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employee-documents",
                Action: "create",
                DescriptionEn: "Upload new employee documents and attachments.",
                DescriptionAr: "رفع مستندات ومرفقات جديدة للموظف.",
                NameEn: "Upload Employee Documents",
                NameAr: "رفع مستندات الموظف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "employee-documents",
                Action: "delete",
                DescriptionEn: "Delete uploaded employee documents.",
                DescriptionAr: "حذف مستندات الموظف المرفوعة.",
                NameEn: "Delete Employee Documents",
                NameAr: "حذف مستندات الموظف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };

    private static IEnumerable<PermissionDefinition> GetScheduleAndAttendancePermissions() =>
        new List<PermissionDefinition>
        {
            // ── Shift Templates ──
            new(
                Resource: "shift-templates",
                Action: "view",
                DescriptionEn: "View Shift Templates records and timing policies.",
                DescriptionAr: "عرض سجلات قوالب الورديات وسياسات التوقيت.",
                NameEn: "View Shift Templates",
                NameAr: "عرض قوالب الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "shift-templates",
                Action: "create",
                DescriptionEn: "Create new Shift Templates records.",
                DescriptionAr: "إنشاء سجلات قوالب ورديات جديدة.",
                NameEn: "Create Shift Templates",
                NameAr: "إنشاء قوالب الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "shift-templates",
                Action: "update",
                DescriptionEn: "Update existing Shift Templates records.",
                DescriptionAr: "تعديل سجلات قوالب الورديات الحالية.",
                NameEn: "Update Shift Templates",
                NameAr: "تعديل قوالب الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "shift-templates",
                Action: "delete",
                DescriptionEn: "Delete Shift Templates records (soft delete).",
                DescriptionAr: "حذف سجلات قوالب الورديات (حذف مؤقت).",
                NameEn: "Delete Shift Templates",
                NameAr: "حذف قوالب الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Work Schedules ──
            new(
                Resource: "work-schedules",
                Action: "view",
                DescriptionEn: "View Work Schedules records and weekly templates.",
                DescriptionAr: "عرض سجلات جداول العمل والقوالب الأسبوعية.",
                NameEn: "View Work Schedules",
                NameAr: "عرض جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "work-schedules",
                Action: "create",
                DescriptionEn: "Create new Work Schedules records.",
                DescriptionAr: "إنشاء سجلات جداول عمل جديدة.",
                NameEn: "Create Work Schedules",
                NameAr: "إنشاء جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "work-schedules",
                Action: "update",
                DescriptionEn: "Update existing Work Schedules records.",
                DescriptionAr: "تعديل سجلات جداول العمل الحالية.",
                NameEn: "Update Work Schedules",
                NameAr: "تعديل جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "work-schedules",
                Action: "delete",
                DescriptionEn: "Delete Work Schedules records (soft delete).",
                DescriptionAr: "حذف سجلات جداول العمل (حذف مؤقت).",
                NameEn: "Delete Work Schedules",
                NameAr: "حذف جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Schedule Assignments ──
            new(
                Resource: "schedule-assignments",
                Action: "view",
                DescriptionEn: "View Schedule Assignments records for employees.",
                DescriptionAr: "عرض سجلات إسناد جداول العمل للموظفين.",
                NameEn: "View Schedule Assignments",
                NameAr: "عرض تكليفات جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "schedule-assignments",
                Action: "create",
                DescriptionEn: "Assign work schedules to employees.",
                DescriptionAr: "إسناد جداول العمل للموظفين.",
                NameEn: "Create Schedule Assignments",
                NameAr: "إسناد جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "schedule-assignments",
                Action: "update",
                DescriptionEn: "Update work schedule assignments.",
                DescriptionAr: "تعديل تكليفات جداول العمل.",
                NameEn: "Update Schedule Assignments",
                NameAr: "تعديل تكليفات جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "schedule-assignments",
                Action: "delete",
                DescriptionEn: "Delete work schedule assignments.",
                DescriptionAr: "إلغاء تكليفات جداول العمل.",
                NameEn: "Delete Schedule Assignments",
                NameAr: "إلغاء تكليفات جداول العمل",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Shift Assignments ──
            new(
                Resource: "shift-assignments",
                Action: "view",
                DescriptionEn: "View Shift Assignments records for specific dates.",
                DescriptionAr: "عرض سجلات تكليفات الورديات لتواريخ محددة.",
                NameEn: "View Shift Assignments",
                NameAr: "عرض تكليفات الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "shift-assignments",
                Action: "create",
                DescriptionEn: "Assign shifts to employees.",
                DescriptionAr: "إسناد الورديات للموظفين.",
                NameEn: "Create Shift Assignments",
                NameAr: "إسناد الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "shift-assignments",
                Action: "update",
                DescriptionEn: "Update shift assignments.",
                DescriptionAr: "تعديل تكليفات الورديات.",
                NameEn: "Update Shift Assignments",
                NameAr: "تعديل تكليفات الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "shift-assignments",
                Action: "delete",
                DescriptionEn: "Delete shift assignments.",
                DescriptionAr: "إلغاء تكليفات الورديات.",
                NameEn: "Delete Shift Assignments",
                NameAr: "إلغاء تكليفات الورديات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Attendance Records ──
            new(
                Resource: "attendance-records",
                Action: "view",
                DescriptionEn: "View daily Attendance Records and logs.",
                DescriptionAr: "عرض سجلات الحضور والانصراف اليومية.",
                NameEn: "View Attendance Records",
                NameAr: "عرض سجلات الحضور والانصراف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-records",
                Action: "create",
                DescriptionEn: "Create manual attendance records.",
                DescriptionAr: "تسجيل حضور وانصراف يدوي للموظفين.",
                NameEn: "Create Attendance Records",
                NameAr: "تسجيل الحضور والانصراف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-records",
                Action: "update",
                DescriptionEn: "Update daily attendance punch records.",
                DescriptionAr: "تعديل بيانات الحضور والانصراف اليومية.",
                NameEn: "Update Attendance Records",
                NameAr: "تعديل سجلات الحضور والانصراف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-records",
                Action: "correct",
                DescriptionEn: "Submit and apply audit-trailed attendance corrections.",
                DescriptionAr: "تقديم وتطبيق تصحيحات الحضور والانصراف الموثقة.",
                NameEn: "Correct Attendance Records",
                NameAr: "تصحيح سجلات الحضور والانصراف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-records",
                Action: "import",
                DescriptionEn: "Import biometric device attendance punch logs.",
                DescriptionAr: "استيراد حركات الحضور من أجهزة البصمة.",
                NameEn: "Import Attendance Logs",
                NameAr: "استيراد حركات الحضور",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-records",
                Action: "approve-overtime",
                DescriptionEn: "Approve overtime hours calculated on attendance punches.",
                DescriptionAr: "اعتماد ساعات العمل الإضافي المحتسبة بالحضور.",
                NameEn: "Approve Overtime",
                NameAr: "اعتماد الساعات الإضافية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-records",
                Action: "confirm-absence",
                DescriptionEn: "Confirm unexplained absence and mark deduction flags.",
                DescriptionAr: "تأكيد حالات الغياب غير المبرر وتحديد علامات الخصم.",
                NameEn: "Confirm Absence",
                NameAr: "تأكيد الغياب",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "attendance-reports",
                Action: "view",
                DescriptionEn: "View attendance summary and punctuality operational reports.",
                DescriptionAr: "عرض تقارير ملخص الحضور والانضباط التشغيلية.",
                NameEn: "View Attendance Reports",
                NameAr: "عرض تقارير الحضور والانصراف",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };

    private static IEnumerable<PermissionDefinition> GetLeaveAndHolidayPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Leave Types ──
            new(
                Resource: "leave-types",
                Action: "view",
                DescriptionEn: "View Leave Types configurations and categories.",
                DescriptionAr: "عرض إعدادات وأنواع الإجازات.",
                NameEn: "View Leave Types",
                NameAr: "عرض أنواع الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "leave-types",
                Action: "manage",
                DescriptionEn: "Create, update, and manage Leave Types policies.",
                DescriptionAr: "إنشاء وتعديل وإدارة سياسات أنواع الإجازات.",
                NameEn: "Manage Leave Types",
                NameAr: "إدارة أنواع الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Leave Balances ──
            new(
                Resource: "leave-balances",
                Action: "view",
                DescriptionEn: "View annual employee Leave Balances and carryovers.",
                DescriptionAr: "عرض أرصدة الإجازات السنوية والمرحلات للموظفين.",
                NameEn: "View Leave Balances",
                NameAr: "عرض أرصدة الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "leave-balances",
                Action: "adjust",
                DescriptionEn: "Manually adjust or carry over annual leave balances.",
                DescriptionAr: "تعديل وتسوية وترحيل أرصدة الإجازات السنوية يدوياً.",
                NameEn: "Adjust Leave Balances",
                NameAr: "تعديل أرصدة الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Leave Requests ──
            new(
                Resource: "leave-requests",
                Action: "view",
                DescriptionEn: "View Leave Requests submitted by employees.",
                DescriptionAr: "عرض طلبات الإجازات المقدمة من الموظفين.",
                NameEn: "View Leave Requests",
                NameAr: "عرض طلبات الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "leave-requests",
                Action: "create",
                DescriptionEn: "Submit new leave requests for employees.",
                DescriptionAr: "تقديم طلبات إجازة جديدة للموظفين.",
                NameEn: "Create Leave Requests",
                NameAr: "إنشاء طلبات الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "leave-requests",
                Action: "approve",
                DescriptionEn: "Approve submitted leave requests.",
                DescriptionAr: "الموافقة على طلبات الإجازات المقدمة.",
                NameEn: "Approve Leave Requests",
                NameAr: "الموافقة على طلبات الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "leave-requests",
                Action: "reject",
                DescriptionEn: "Reject submitted leave requests with reason.",
                DescriptionAr: "رفض طلبات الإجازات المقدمة مع ذكر السبب.",
                NameEn: "Reject Leave Requests",
                NameAr: "رفض طلبات الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "leave-requests",
                Action: "cancel",
                DescriptionEn: "Cancel approved or pending leave requests.",
                DescriptionAr: "إلغاء طلبات الإجازات المعتمدة أو المعلقة.",
                NameEn: "Cancel Leave Requests",
                NameAr: "إلغاء طلبات الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Leave Reports ──
            new(
                Resource: "leave-reports",
                Action: "view",
                DescriptionEn: "View leave utilization and balance reports.",
                DescriptionAr: "عرض تقارير استهلاك وأرصدة الإجازات.",
                NameEn: "View Leave Reports",
                NameAr: "عرض تقارير الإجازات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Public Holidays ──
            new(
                Resource: "public-holidays",
                Action: "view",
                DescriptionEn: "View official Public Holidays calendars.",
                DescriptionAr: "عرض تقويم العطلات الرسمية المعتمدة.",
                NameEn: "View Public Holidays",
                NameAr: "عرض العطلات الرسمية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "public-holidays",
                Action: "manage",
                DescriptionEn: "Create, update, and manage official Public Holidays.",
                DescriptionAr: "إنشاء وتعديل وإدارة العطلات الرسمية.",
                NameEn: "Manage Public Holidays",
                NameAr: "إدارة العطلات الرسمية",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };
}


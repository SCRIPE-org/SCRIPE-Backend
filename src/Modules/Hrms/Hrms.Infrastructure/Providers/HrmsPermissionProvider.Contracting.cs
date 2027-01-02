using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetContractingPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Projects & Construction Sites ──
            Perm("hrms-projects", "view", "View Contracting Projects & Sites", "عرض مشاريع ومواقع العمل", "View contracting projects, construction sites, and workforce assignments.", "عرض المشاريع ومواقع العمل وتكليفات العمالة."),
            Perm("hrms-projects", "create", "Create Contracting Projects & Sites", "إنشاء مشاريع ومواقع العمل", "Create contracting projects and construction sites.", "إنشاء مشاريع ومواقع عمل جديدة."),
            Perm("hrms-projects", "update", "Update Contracting Projects & Sites", "تعديل مشاريع ومواقع العمل", "Update projects, sites, geofences, and project staff assignments.", "تعديل المشاريع والمواقع والنطاقات الجغرافية والتكليفات."),
            Perm("hrms-projects", "delete", "Delete Contracting Projects & Sites", "حذف مشاريع ومواقع العمل", "Delete unused contracting projects and construction sites.", "حذف المشاريع والمواقع غير المرتبطة ببيانات."),
            // ── Daily-Wage Labour ──
            Perm("daily-wages", "view", "View Daily-Wage Entries", "عرض أجور العمالة اليومية", "View daily-wage attendance entries and summaries.", "عرض سجلات وملخصات العمالة اليومية."),
            Perm("daily-wages", "create", "Create Daily-Wage Entries", "إنشاء سجلات يومية", "Record and submit daily-wage worker payable units.", "تسجيل وإرسال يوميات العمل للعمالة اليومية."),
            Perm("daily-wages", "approve", "Approve Daily-Wage Entries", "اعتماد سجلات اليومية", "Approve or reject daily-wage entries for payroll.", "اعتماد أو رفض يوميات العمل للصرف في الرواتب."),
            // ── Project Labour Cost Allocation ──
            Perm("project-cost-allocations", "view", "View Project Labour Costs", "عرض تكاليف عمالة المشاريع", "View and export project labour cost allocation batches.", "عرض وتصدير توزيع تكاليف عمالة المشاريع."),
            Perm("project-cost-allocations", "calculate", "Generate Project Labour Costs", "احتساب توزيع تكاليف المشاريع", "Generate project labour cost allocations from finalized payroll runs.", "إنشاء توزيع تكاليف العمالة من مسيرات الرواتب المعتمدة."),
            Perm("project-cost-allocations", "approve", "Finalize Project Labour Costs", "اعتماد توزيع تكاليف المشاريع", "Finalize and seal project labour cost allocation batches.", "اعتماد وإغلاق دفعات توزيع تكاليف العمالة."),
            // ── Employee Advances ──
            Perm("employee-advances", "view", "View Employee Advances", "عرض سلف الموظفين", "View employee advance requests, balances, and schedules.", "عرض طلبات وأرصدة وجداول سداد سلف الموظفين."),
            Perm("employee-advances", "create", "Request Employee Advances", "طلب سلف الموظفين", "Create and submit employee advance requests.", "إنشاء وإرسال طلبات سلف الموظفين."),
            Perm("employee-advances", "approve", "Approve & Disburse Advances", "اعتماد وصرف السلف", "Approve, reject, disburse, and record advance repayments.", "اعتماد ورفض وصرف وتسوية سلف الموظفين."),
            // ── Employee Penalties ──
            Perm("employee-penalties", "view", "View Employee Penalties", "عرض جزاءات الموظفين", "View employee disciplinary penalties and deduction statuses.", "عرض جزاءات الموظفين وحالات الخصم."),
            Perm("employee-penalties", "create", "Record Employee Penalties", "تسجيل جزاءات الموظفين", "Record and submit employee disciplinary penalties.", "تسجيل وإرسال الجزاءات التأديبية للموظفين."),
            Perm("employee-penalties", "approve", "Approve Employee Penalties", "اعتماد جزاءات الموظفين", "Approve, reject, or waive employee penalties.", "اعتماد أو رفض أو إلغاء جزاءات الموظفين."),
            // ── Employee Custody ──
            Perm("employee-custody", "view", "View Employee Custody", "عرض عهد الموظفين", "View assigned and returned company custody items.", "عرض العهد المسلمة والمرتجعة للموظفين."),
            Perm("employee-custody", "manage", "Manage Employee Custody", "إدارة عهد الموظفين", "Issue, update, and record returns for employee custody assets.", "تسليم وتحديث واستلام عهد الموظفين."),
            // ── Statutory Compliance (Tax & Social Insurance) ──
            Perm("statutory-compliance", "view", "View Statutory Reports", "عرض التقارير القانونية", "View social insurance (NOSI) and income tax compliance reports.", "عرض تقارير التأمينات الاجتماعية وضريبة الدخل."),
            Perm("statutory-compliance", "export", "Export Statutory Reports", "تصدير التقارير القانونية", "Export statutory social insurance and tax reports (CSV/XLSX/PDF).", "تصدير تقارير التأمينات وضريبة الدخل (CSV/XLSX/PDF)."),
            // ── Payroll Bank Payment Files ──
            Perm("payroll-bank-files", "view", "View Bank Payment Files", "عرض ملفات تحويل الرواتب", "Preview payroll bank payment eligibility and batch history.", "معاينة استحقاق وسجل ملفات تحويل الرواتب للبنوك."),
            Perm("payroll-bank-files", "export", "Generate & Export Bank Files", "إنشاء وتصدير ملفات البنوك", "Generate, download, and void payroll bank payment files.", "إنشاء وتحميل وإلغاء ملفات دفع الرواتب للبنوك."),
            // ── Site-Scoped Access, Foreman Muster & End-of-Service ──
            Perm("hrms-projects", "manage-all-sites", "Manage All Construction Sites", "إدارة جميع مواقع العمل", "Bypass construction-site assignment scoping to manage all tenant sites.", "تجاوز تقييد الموقع لإدارة جميع مواقع العمل بالمنشأة."),
            Perm("daily-wages", "muster", "Foreman Crew Muster Roll", "كشف حضور طاقم الموقع", "Record batch daily crew attendance muster rolls for assigned sites.", "تسجيل كشوف الحضور الجماعي لفرق العمل بالمواقع المعينة."),
            Perm("end-of-service", "view", "View End-of-Service Settlements", "عرض تسويات نهاية الخدمة", "View end-of-service settlements, clearances, and separation documents.", "عرض تسويات نهاية الخدمة وإخلاء الطرف ومستندات إنهاء الخدمة."),
            Perm("end-of-service", "calculate", "Calculate End-of-Service", "احتساب نهاية الخدمة", "Calculate settlements and update multi-department clearance checklists.", "احتساب مكافأة نهاية الخدمة وتحديث قائمة إخلاء الطرف."),
            Perm("end-of-service", "approve", "Approve & Finalize End-of-Service", "اعتماد تسويات نهاية الخدمة", "Approve, finalize, or cancel end-of-service settlements.", "اعتماد وإغلاق أو إلغاء تسويات نهاية الخدمة."),
        };

    private static PermissionDefinition Perm(
        string resource,
        string action,
        string nameEn,
        string nameAr,
        string descEn,
        string descAr
    ) =>
        new(
            Resource: resource,
            Action: action,
            DescriptionEn: descEn,
            DescriptionAr: descAr,
            NameEn: nameEn,
            NameAr: nameAr,
            Category: "HRMS Management",
            RequiredModule: "Hrms",
            RequiredFeature: "Hrms.Enabled"
        );
}

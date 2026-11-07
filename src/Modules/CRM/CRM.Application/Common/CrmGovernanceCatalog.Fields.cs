using CRM.Application.DTOs.Catalogs;
namespace CRM.Application.Common;
/// <summary>
/// Represents CrmGovernanceCatalog in the CRM module.
/// </summary>

public static partial class CrmGovernanceCatalog
{
    private static IReadOnlyList<CrmScopedPermissionOptionDto> GetScopedPermissions() =>
            [
                new("crm.overview.read", "View CRM Overview", "عرض نظرة عامة CRM", "Overview"),
                new("crm.leads.read", "Read Leads", "قراءة العملاء المحتملين", "Leads"),
                new("crm.leads.create", "Create Leads", "إنشاء عملاء محتملين", "Leads"),
                new("crm.leads.update", "Update Leads", "تحديث العملاء المحتملين", "Leads"),
                new(
                    "crm.leads.qualify",
                    "Qualify / Convert Leads",
                    "تأهيل وتحويل العملاء المحتملين",
                    "Leads"
                ),
                new("crm.accounts.read", "Read Accounts", "قراءة الحسابات", "Accounts & Contacts"),
                new(
                    "crm.accounts.create",
                    "Create Accounts",
                    "إنشاء الحسابات",
                    "Accounts & Contacts"
                ),
                new(
                    "crm.accounts.update",
                    "Update Accounts",
                    "تحديث الحسابات",
                    "Accounts & Contacts"
                ),
                new(
                    "crm.contacts.read",
                    "Read Contacts",
                    "قراءة جهات الاتصال",
                    "Accounts & Contacts"
                ),
                new(
                    "crm.contacts.create",
                    "Create Contacts",
                    "إنشاء جهات الاتصال",
                    "Accounts & Contacts"
                ),
                new(
                    "crm.contacts.update",
                    "Update Contacts",
                    "تحديث جهات الاتصال",
                    "Accounts & Contacts"
                ),
                new(
                    "crm.opportunities.read",
                    "Read Deals / Opportunities",
                    "قراءة الفرص البيعية",
                    "Deals"
                ),
                new("crm.opportunities.create", "Create Deals", "إنشاء الفرص البيعية", "Deals"),
                new("crm.opportunities.update", "Update Deals", "تحديث الفرص البيعية", "Deals"),
                new("crm.opportunities.stage", "Advance Deal Stage", "تغيير مرحلة الفرصة", "Deals"),
                new(
                    "crm.opportunities.stage.override",
                    "Override Deal Stage / Gate",
                    "تجاوز شروط مراحل الفرص",
                    "Deals"
                ),
                new(
                    "crm.opportunities.close",
                    "Close Deal (Won / Lost)",
                    "إغلاق الفرص البيعية",
                    "Deals"
                ),
                new(
                    "crm.opportunities.reopen",
                    "Reopen Closed Deal",
                    "إعادة فتح الفرص المغلقة",
                    "Deals"
                ),
                new("crm.activities.read", "Read Activities", "قراءة الأنشطة", "Activities"),
                new("crm.activities.create", "Log Activities", "تسجيل الأنشطة", "Activities"),
                new(
                    "crm.activities.followup",
                    "Manage Activity Follow-ups",
                    "إدارة متابعات الأنشطة",
                    "Activities"
                ),
                new(
                    "crm.communications.send",
                    "Send CRM Communications",
                    "إرسال مراسلات CRM",
                    "Activities"
                ),
                new("crm.pipelines.read", "Read Pipelines", "قراءة خطوط البيع", "Governance"),
                new(
                    "crm.pipelines.manage",
                    "Manage Pipelines & Workflows",
                    "إدارة خطوط البيع ومسارات العمل",
                    "Governance"
                ),
                new(
                    "crm.workflow_roles.manage",
                    "Manage Pipeline & Workflow Roles",
                    "إدارة أدوار خطوط البيع ومسارات العمل",
                    "Governance"
                ),
                new(
                    "crm.settings.manage",
                    "Manage CRM Settings",
                    "إدارة إعدادات CRM",
                    "Governance"
                ),
                new(
                    "crm.roles.manage_scoped",
                    "Manage Scoped CRM Roles",
                    "إدارة أدوار المبيعات المخصصة",
                    "Governance"
                ),
                new(
                    "crm.records.assign",
                    "Assign Record Ownership",
                    "تعيين ملكية السجلات",
                    "Governance"
                ),
                new("crm.reports.read", "Read CRM Reports", "قراءة تقارير CRM", "Reports"),
                new("crm.reports.export", "Export CRM Reports", "تصدير تقارير CRM", "Reports"),
        ];

    private static IReadOnlyList<CrmWorkflowSystemFieldDto> GetSystemFields() =>
            [
                new(
                    "partyId",
                    "Customer Account / Contact (Party)",
                    "حساب العميل / جهة الاتصال",
                    "both",
                    "text"
                ),
                new(
                    "estimatedAmount",
                    "Estimated Deal Amount",
                    "القيمة التقديرية للصفقة",
                    "deal",
                    "number"
                ),
                new("discountPercent", "Quote Discount %", "نسبة الخصم %", "deal", "number"),
                new(
                    "targetCloseDate",
                    "Target Close Date",
                    "تاريخ الإغلاق المستهدف",
                    "deal",
                    "date"
                ),
                new(
                    "primaryContactRole",
                    "Buying Committee Stakeholder Role",
                    "دور صاحب المصلحة في لجنة الشراء",
                    "deal",
                    "select"
                ),
                new(
                    "nextStepSummary",
                    "Next Commercial Step Summary",
                    "ملخص الخطوة التجارية التالية",
                    "both",
                    "text"
                ),
                new(
                    "lossReason",
                    "Closed-Lost / Rejection Reason",
                    "سبب الخسارة أو الاستبعاد",
                    "both",
                    "text"
                ),
                new(
                    "leadPhoneOrEmail",
                    "Verified Phone or Email",
                    "الهاتف أو البريد الإلكتروني المؤكد",
                    "lead",
                    "text"
                ),
                new(
                    "leadSourceChannel",
                    "Lead Acquisition Source",
                    "مصدر استقطاب العميل المحتمل",
                    "lead",
                    "select"
                ),
                new(
                    "leadBantNotes",
                    "BANT Qualification Summary",
                    "ملخص تأهيل الميزانية والاحتياج BANT",
                    "lead",
                    "text"
                ),
        ];

    private static IReadOnlyList<CrmRuleOperatorOptionDto> GetRuleOperators() =>
            [
                new("equals", "=", "Equals (=)", "يساوي (=)"),
                new("not_equals", "!=", "Not Equals (!=)", "لا يساوي (!=)"),
                new("greater_than", ">", "Greater Than (>)", "أكبر من (>)"),
                new("greater_or_equal", ">=", "Greater or Equal (>=)", "أكبر أو يساوي (>=)"),
                new("less_than", "<", "Less Than (<)", "أقل من (<)"),
                new("less_or_equal", "<=", "Less or Equal (<=)", "أقل أو يساوي (<=)"),
                new("in", "IN", "In Set (comma-separated)", "ضمن المجموعة (مفصول بفواصل)"),
                new("not_empty", "NOT EMPTY", "Is Not Empty", "غير فارغ"),
        ];

}

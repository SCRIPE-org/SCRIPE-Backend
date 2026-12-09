using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Retail, IT, and CRM departmental role template definitions for development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static IReadOnlyList<(
        string Suffix,
        string NameEn,
        string NameAr,
        string DescEn,
        string DescAr,
        Func<Permission, bool> Selector
    )> GetRetailItAndCrmRoleTemplates() =>
        [
            // Store, Procurement & Retail
            (
                "STORE_MGR",
                "Pro Shop & Sports Retail Manager",
                "مدير متجر الأدوات والملابس الرياضية",
                "Manages club merchandise, racket stringing services, and sports equipment sales",
                "إدارة متجر النادي ومبيعات الملابس وخدمات صيانة وشد مضارب التنس والبادل",
                p =>
                    (
                        p.Resource == "party-people"
                        || p.Resource == "parties"
                        || p.Resource.StartsWith(
                            "catalog-pricing.",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    && p.Action == "view"
            ),
            (
                "PROCUREMENT_MGR",
                "Equipment Procurement & Supply Chain Lead",
                "مدير المشتريات والتجهيزات الرياضية",
                "Sources sports equipment, turf fertilizer, swimming chemicals, and uniforms",
                "التعاقد مع موردي المستلزمات الرياضية والأسمدة ومعدات النادي",
                p =>
                    (p.Resource == "party-organizations" && p.Action == "view")
                    || p.Resource.Contains("work-item", StringComparison.OrdinalIgnoreCase)
            ),
            // IT & Infrastructure
            (
                "IT_SUPPORT",
                "On-Premises IT & Network Technician",
                "أخصائي نظم المعلومات والشبكات بالمقر",
                "Maintains turnstile Wi-Fi, POS cash registers, scoreboard connectivity, and servers",
                "صيانة شبكات الملاعب والاتصال بنقاط البيع والشاشات وأجهزة البوابات",
                p =>
                    p.Resource.Contains("system", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("integration", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "CUSTOM_FIELDS_ADM",
                "Attributes & Taxonomy Architect",
                "مدير الحقول المخصصة وتصنيفات البيانات",
                "Customizes member registration forms, court attributes, and player medical metadata",
                "تخصيص نماذج تسجيل الأعضاء وخصائص الملاعب والبيانات الطبية",
                p =>
                    p.Resource.Contains("custom", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "parties" && p.Action == "view")
            ),
            (
                "INTEGRATIONS_SPEC",
                "API & Webhook Integrations Specialist",
                "أخصائي التكامل البرمجي والربط السحابي",
                "Configures third-party payment gateways, federation API feeds, and booking webhooks",
                "إعداد بوابات الدفع الإلكتروني والربط مع أنظمة الاتحادات الرياضية",
                p =>
                    p.Resource.Contains("integration", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("webhook", StringComparison.OrdinalIgnoreCase)
            ),
            // Commercial & CRM Operations
            (
                "CRM_MANAGER",
                "Commercial CRM Manager",
                "مدير علاقات العملاء والمبيعات",
                "Manages end-to-end commercial pipeline, leads, opportunities, deals, stage overrides, and pipeline structures",
                "إدارة خطوط المبيعات والفرص البيعية وتجاوز المراحل وإعدادات نظام العملاء",
                p =>
                    p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "workspaces.crm.access"
            ),
            (
                "CRM_SALES_REP",
                "Commercial Sales Representative",
                "مندوب المبيعات والفرص التجارية",
                "Manages leads, commercial accounts, contacts, and opportunities with stage progression without stage override or pipeline management privileges",
                "متابعة العملاء والفرص البيعية وتحديث المراحل دون صلاحية التجاوز أو تعديل خطوط البيع",
                p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
                    && !(p.Resource == "crm.pipelines" && p.Action == "manage")
                    && !(
                        p.Resource == "crm.opportunities"
                        && (p.Action == "stage.override" || p.Action == "reopen")
                    )
                    && !(p.Resource == "crm.reports" && p.Action == "export")
            ),
            (
                "CRM_SALES_REP_COLLAB",
                "Collaborative Sales Representative",
                "مندوب مبيعات تعاوني",
                "Open-tenant read collaboration across leads, accounts, contacts, and deals with own-record write control",
                "قراءة تعاونية عبر المنشأة للعملاء والحسابات والفرص مع صلاحية التعديل على السجلات المملوكة فقط",
                p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
                    && !p.Resource.Equals("crm.grants", StringComparison.OrdinalIgnoreCase)
                    && !p.Resource.Equals("crm.workflow_roles", StringComparison.OrdinalIgnoreCase)
                    && !(p.Resource == "crm.pipelines" && (p.Action == "manage" || p.Action == "restricted.override"))
                    && !(p.Resource == "crm.opportunities" && (p.Action == "stage.override" || p.Action == "reopen"))
                    && !(p.Resource == "crm.reports" && p.Action == "export")
            ),
            (
                "CRM_SALES_REP_TEAM",
                "Team-Based Sales Representative",
                "مندوب مبيعات الفريق",
                "Team-scoped visibility across assigned sales teams with own-record mutation discipline",
                "رؤية على مستوى فرق المبيعات المسندة مع تعديل السجلات المملوكة فقط",
                p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
                    && !p.Resource.Equals("crm.grants", StringComparison.OrdinalIgnoreCase)
                    && !p.Resource.Equals("crm.workflow_roles", StringComparison.OrdinalIgnoreCase)
                    && !(p.Resource == "crm.pipelines" && (p.Action == "manage" || p.Action == "restricted.override"))
                    && !(p.Resource == "crm.opportunities" && (p.Action == "stage.override" || p.Action == "reopen"))
                    && !(p.Resource == "crm.reports" && p.Action == "export")
            ),
            (
                "CRM_SALES_REP_PRIVATE",
                "Private Portfolio Sales Representative",
                "مندوب مبيعات بمحفظة خاصة",
                "Strict own-record isolation for leads and opportunities with team-shared accounts and contacts",
                "عزل كامل للعملاء المحتملين والفرص المملوكة فقط مع مشاركة الحسابات وجهات الاتصال داخل الفريق",
                p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
                    && !p.Resource.Equals("crm.grants", StringComparison.OrdinalIgnoreCase)
                    && !p.Resource.Equals("crm.workflow_roles", StringComparison.OrdinalIgnoreCase)
                    && !(p.Resource == "crm.pipelines" && (p.Action == "manage" || p.Action == "restricted.override"))
                    && !(p.Resource == "crm.opportunities" && (p.Action == "stage.override" || p.Action == "reopen"))
                    && !(p.Resource == "crm.reports" && p.Action == "export")
            ),
            (
                "CRM_SALES_MANAGER",
                "Sales Team Manager",
                "مدير فريق المبيعات",
                "Oversees managed sales teams and direct reports with reassignment, stage override, and approval authority",
                "الإشراف على فرق المبيعات والمرؤوسين مع صلاحيات إعادة التعيين وتجاوز المراحل والاعتمادات",
                p =>
                    (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        || p.Resource == "workspaces.crm.access"
                    )
                    && !(p.Resource == "crm.pipelines" && p.Action == "restricted.override")
            ),
            (
                "CRM_EXEC_VIEWER",
                "Executive Read-Only Commercial Oversight",
                "إشراف تنفيذي تجاري (قراءة فقط)",
                "Tenant-wide read-only visibility across pipelines, deals, accounts, and commercial reports with approval authority",
                "رؤية تنفيذية شاملة للقراءة فقط عبر خطوط البيع والصفقات والتقارير التجارية مع صلاحية الاعتماد",
                p =>
                    p.Resource == "workspaces.crm.access"
                    || (
                        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                        && (p.Action == "read" || p.Action == "view" || p.Action == "export" || p.Action == "decide")
                    )
            ),
            (
                "CRM_OPS_ADMIN",
                "CRM Operations Administrator",
                "مدير عمليات وإعدادات CRM",
                "Full tenant-wide commercial governance across pipelines, settings, workflow roles, manager grants, and audit oversight",
                "إدارة شاملة لحوكمة CRM وخطوط البيع والإعدادات وأدوار مسارات العمل ومنح الوصول",
                p =>
                    p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
                    || p.Resource == "workspaces.crm.access"
            ),
            (
                "HR_MGR",
                "HR & Workforce Operations Manager",
                "مدير الموارد البشرية وشؤون العاملين",
                "Manages staff lifecycle, contracts, schedules, attendance, leaves, and organizational hierarchy",
                "إدارة شؤون الموظفين والعقود وجداول العمل والحضور والإجازات والهيكل التنظيمي",
                p =>
                    (
                        p.Resource == "hrms-overview"
                        || p.Resource == "hrms-reports"
                        || p.Resource == "staff-members"
                        || p.Resource == "employment-records"
                        || p.Resource == "employment-contracts"
                        || p.Resource == "personal-records"
                        || p.Resource == "employee-documents"
                        || p.Resource == "staff-assignments"
                        || p.Resource == "staff-competencies"
                        || p.Resource == "qualifications"
                        || p.Resource == "certifications"
                        || p.Resource == "staff-availabilities"
                        || p.Resource == "job-grades"
                        || p.Resource == "job-positions"
                        || p.Resource == "shift-templates"
                        || p.Resource == "work-schedules"
                        || p.Resource == "attendance-records"
                        || p.Resource == "leave-types"
                        || p.Resource == "public-holidays"
                        || p.Resource == "leave-balances"
                        || p.Resource == "leave-requests"
                        || p.Resource == "compensation"
                        || p.Resource == "compensation-components"
                        || p.Resource == "candidates"
                        || p.Resource == "interviews"
                        || p.Resource == "departments"
                        || p.Resource == "branches"
                        || p.Resource == "sites"
                        || p.Resource == "teams"
                        || p.Resource == "business-units"
                        || p.Resource == "legal-entities"
                        || (p.Resource == "dashboard" && p.Action == "view")
                    )
            ),
            (
                "BRANCH_MGR",
                "Branch Operations Manager",
                "مدير عمليات الفرع",
                "Supervises branch-scoped staff attendance, shift coverage, and leave approvals",
                "الإشراف على حضور ومناوبات وإجازات موظفي الفرع المعين فقط",
                p =>
                    (p.Resource == "hrms-overview" && p.Action == "view")
                    || (p.Resource == "staff-members" && p.Action == "view")
                    || (p.Resource == "employment-records" && p.Action == "view")
                    || (p.Resource == "staff-assignments" && p.Action == "view")
                    || (
                        p.Resource == "attendance-records"
                        && (
                            p.Action == "view"
                            || p.Action == "correct"
                            || p.Action == "approve-overtime"
                            || p.Action == "confirm-absence"
                        )
                    )
                    || (
                        p.Resource == "leave-requests"
                        && (
                            p.Action == "view"
                            || p.Action == "create"
                            || p.Action == "approve"
                            || p.Action == "reject"
                        )
                    )
                    || (p.Resource == "leave-balances" && p.Action == "view")
                    || (p.Resource == "work-schedules" && p.Action == "view")
                    || (p.Resource == "shift-templates" && p.Action == "view")
                    || (p.Resource == "candidates" && p.Action == "view")
                    || (p.Resource == "interviews" && p.Action == "view")
                    || (p.Resource == "branches" && p.Action == "view")
                    || (p.Resource == "departments" && p.Action == "view")
                    || (p.Resource == "teams" && p.Action == "view")
            ),
            (
                "HR_AUDITOR",
                "HR & Payroll Compliance Auditor",
                "مدقق الامتثال للموارد البشرية والرواتب",
                "Read-only HRMS & organizational compliance inspection with redacted salary and PII fields",
                "مراجعة وتدقيق سجلات الموارد البشرية والهيكل التنظيمي للامتثال دون عرض الرواتب أو البيانات السرية",
                p =>
                    p.Action == "view"
                        && (
                            p.Resource == "hrms-overview"
                            || p.Resource == "hrms-reports"
                            || p.Resource == "staff-members"
                            || p.Resource == "employment-records"
                            || p.Resource == "employment-contracts"
                            || p.Resource == "personal-records"
                            || p.Resource == "employee-documents"
                            || p.Resource == "staff-assignments"
                            || p.Resource == "staff-competencies"
                            || p.Resource == "qualifications"
                            || p.Resource == "certifications"
                            || p.Resource == "staff-availabilities"
                            || p.Resource == "job-grades"
                            || p.Resource == "job-positions"
                            || p.Resource == "shift-templates"
                            || p.Resource == "work-schedules"
                            || p.Resource == "attendance-records"
                            || p.Resource == "leave-types"
                            || p.Resource == "public-holidays"
                            || p.Resource == "leave-balances"
                            || p.Resource == "leave-requests"
                            || p.Resource == "payroll"
                            || p.Resource == "candidates"
                            || p.Resource == "interviews"
                            || p.Resource == "departments"
                            || p.Resource == "branches"
                            || p.Resource == "sites"
                            || p.Resource == "teams"
                        )
                    || (p.Resource == "branches" && p.Action == "scope-override")
            ),
        ];
}

using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Commercial CRM role template definitions for Option D visibility models.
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
    )> GetCrmRoleTemplates() =>
        [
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
                    && !(
                        p.Resource == "crm.pipelines"
                        && (p.Action == "manage" || p.Action == "restricted.override")
                    )
                    && !(
                        p.Resource == "crm.opportunities"
                        && (p.Action == "stage.override" || p.Action == "reopen")
                    )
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
                    && !(
                        p.Resource == "crm.pipelines"
                        && (p.Action == "manage" || p.Action == "restricted.override")
                    )
                    && !(
                        p.Resource == "crm.opportunities"
                        && (p.Action == "stage.override" || p.Action == "reopen")
                    )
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
                    && !(
                        p.Resource == "crm.pipelines"
                        && (p.Action == "manage" || p.Action == "restricted.override")
                    )
                    && !(
                        p.Resource == "crm.opportunities"
                        && (p.Action == "stage.override" || p.Action == "reopen")
                    )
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
                        && (
                            p.Action == "read"
                            || p.Action == "view"
                            || p.Action == "export"
                            || p.Action == "decide"
                        )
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
        ];
}

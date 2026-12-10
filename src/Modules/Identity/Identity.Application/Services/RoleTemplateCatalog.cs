using Core.Application.Authorization;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Production, tenant-agnostic catalog of curated enterprise role templates.
/// Templates are filtered at runtime by each tenant's active Edition features and permission pool
/// and never hardcode any tenant identifier.
/// </summary>
public static class RoleTemplateCatalog
{
    public static IReadOnlyList<RoleTemplateDefinition> All { get; } =
    [
        new(
            Key: "crm_sales_rep_private",
            DefaultCode: "CRM_SALES_REP_PRIVATE",
            Category: "CRM",
            RequiredFeatureName: "CRM.Enabled",
            NameEn: "Private Portfolio Sales Representative",
            NameAr: "مندوب مبيعات بمحفظة خاصة",
            DescriptionEn: "Strict coworker isolation for leads and opportunities (own records only), with team-shared accounts/contacts read access and own-record write control.",
            DescriptionAr: "عزل كامل بين الزملاء للعملاء المحتملين والفرص البيعية (السجلات المملوكة فقط)، مع قراءة مشتركة للحسابات وجهات الاتصال على مستوى الفريق وتعديل السجلات المملوكة فقط.",
            ReadScopeSummary: RecordScopeNames.Own,
            WriteScopeSummary: RecordScopeNames.Own,
            RecommendedForEn: "Commission-based sales reps who must not view or poach coworker leads and deals",
            RecommendedForAr: "مندوبو المبيعات بالعمولة الذين يجب منعهم من الاطلاع على عملاء وصفقات زملائهم",
            ResolvePermission: ResolvePrivateSalesRep
        ),
        new(
            Key: "crm_sales_rep_team",
            DefaultCode: "CRM_SALES_REP_TEAM",
            Category: "CRM",
            RequiredFeatureName: "CRM.Enabled",
            NameEn: "Team-Based Sales Representative",
            NameAr: "مندوب مبيعات الفريق",
            DescriptionEn: "Collaborative read visibility across assigned sales teams with strict own-record mutation discipline.",
            DescriptionAr: "رؤية قراءة تعاونية عبر فرق المبيعات المسندة مع قصر التعديلات على السجلات المملوكة فقط.",
            ReadScopeSummary: RecordScopeNames.Team,
            WriteScopeSummary: RecordScopeNames.Own,
            RecommendedForEn: "Pod-based or territory sales teams that collaborate on visibility while protecting record ownership",
            RecommendedForAr: "فرق المبيعات الميدانية التي تتعاون في الاطلاع مع حماية ملكية الصفقات والعملاء",
            ResolvePermission: ResolveTeamSalesRep
        ),
        new(
            Key: "crm_sales_manager",
            DefaultCode: "CRM_SALES_MANAGER",
            Category: "CRM",
            RequiredFeatureName: "CRM.Enabled",
            NameEn: "Sales Team Manager",
            NameAr: "مدير فريق المبيعات",
            DescriptionEn: "Oversees managed teams and direct reports with full visibility, governed ownership reassignment, stage overrides, and deal approvals.",
            DescriptionAr: "إشراف كامل على فرق المبيعات والمرؤوسين مع صلاحيات إعادة تعيين الملكية المحوكمة وتجاوز المراحل واعتماد الصفقات.",
            ReadScopeSummary: RecordScopeNames.ManagedTeams,
            WriteScopeSummary: RecordScopeNames.ManagedTeams,
            RecommendedForEn: "Sales managers and team leads supervising reps, reviewing pipelines, and approving stage transitions",
            RecommendedForAr: "مديرو وقادة فرق المبيعات المشرفون على المندوبين ومراجعة خطوط البيع واعتماد الانتقالات",
            ResolvePermission: ResolveSalesManager
        ),
        new(
            Key: "crm_executive_viewer",
            DefaultCode: "CRM_EXEC_VIEWER",
            Category: "CRM",
            RequiredFeatureName: "CRM.Enabled",
            NameEn: "Executive Read-Only Oversight",
            NameAr: "إشراف تنفيذي تجاري (قراءة فقط)",
            DescriptionEn: "Tenant-wide read-only visibility across all CRM leads, opportunities, accounts, contacts, and reports plus executive approval authority.",
            DescriptionAr: "رؤية تنفيذية شاملة للقراءة فقط عبر كافة العملاء والفرص والحسابات والتقارير التجارية مع صلاحية الاعتماد التنفيذي.",
            ReadScopeSummary: RecordScopeNames.TenantAll,
            WriteScopeSummary: "read_only",
            RecommendedForEn: "Directors, VPs, and finance/legal reviewers who need full pipeline visibility and approval sign-off without mutating sales data",
            RecommendedForAr: "المديرون التنفيذيون ومراجعو المالية والقانون الذين يحتاجون رؤية شاملة واعتماد الصفقات دون تعديل بيانات المبيعات",
            ResolvePermission: ResolveExecutiveViewer
        ),
        new(
            Key: "crm_ops_admin",
            DefaultCode: "CRM_OPS_ADMIN",
            Category: "CRM",
            RequiredFeatureName: "CRM.Enabled",
            NameEn: "CRM Operations Administrator",
            NameAr: "مدير عمليات وإعدادات CRM",
            DescriptionEn: "Full tenant-wide commercial governance across all CRM records, pipelines, workflow roles, settings, manager delegation grants, and restricted pipeline oversight.",
            DescriptionAr: "حوكمة تجارية شاملة على مستوى المنشأة لكافة سجلات CRM وخطوط البيع وأدوار مسارات العمل والإعدادات ومنح التفويض.",
            ReadScopeSummary: RecordScopeNames.TenantAll,
            WriteScopeSummary: RecordScopeNames.TenantAll,
            RecommendedForEn: "Revenue operations leads and CRM administrators managing tenant-wide pipelines, rules, and data hygiene",
            RecommendedForAr: "مسؤولو عمليات الإيرادات ومديرو نظام CRM لإدارة خطوط البيع والقواعد وجودة البيانات",
            ResolvePermission: ResolveCrmOpsAdmin
        ),
    ];

    public static RoleTemplateDefinition? FindByKey(string? key) =>
        string.IsNullOrWhiteSpace(key)
            ? null
            : All.FirstOrDefault(t =>
                string.Equals(t.Key, key.Trim(), StringComparison.OrdinalIgnoreCase)
            );

    private static bool IsCrmOrWorkspacePermission(Permission p) =>
        p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase)
        || string.Equals(p.Resource, "workspaces.crm.access", StringComparison.OrdinalIgnoreCase);

    private static bool IsRepExcludedPermission(Permission p) =>
        p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
        || p.Resource.Equals("crm.grants", StringComparison.OrdinalIgnoreCase)
        || p.Resource.Equals("crm.workflow_roles", StringComparison.OrdinalIgnoreCase)
        || p.Resource.Equals("crm.approvals", StringComparison.OrdinalIgnoreCase)
        || (
            p.Resource.Equals("crm.fulfillment", StringComparison.OrdinalIgnoreCase)
            && p.Action.Equals("request", StringComparison.OrdinalIgnoreCase)
        )
        || p.Action.Equals("import", StringComparison.OrdinalIgnoreCase)
        || (
            p.Resource.Equals("crm.leads", StringComparison.OrdinalIgnoreCase)
            && p.Action.Equals("triage_unassigned", StringComparison.OrdinalIgnoreCase)
        )
        || (
            p.Resource.Equals("crm.pipelines", StringComparison.OrdinalIgnoreCase)
            && (
                p.Action.Equals("manage", StringComparison.OrdinalIgnoreCase)
                || p.Action.Equals("restricted.override", StringComparison.OrdinalIgnoreCase)
            )
        )
        || (
            p.Resource.Equals("crm.opportunities", StringComparison.OrdinalIgnoreCase)
            && (
                p.Action.Equals("stage.override", StringComparison.OrdinalIgnoreCase)
                || p.Action.Equals("reopen", StringComparison.OrdinalIgnoreCase)
            )
        )
        || (
            p.Resource.Equals("crm.records", StringComparison.OrdinalIgnoreCase)
            && p.Action.Equals("assign", StringComparison.OrdinalIgnoreCase)
        )
        || (
            p.Resource.Equals("crm.reports", StringComparison.OrdinalIgnoreCase)
            && p.Action.Equals("export", StringComparison.OrdinalIgnoreCase)
        );

    private static (bool Included, string? RecordScope) ResolvePrivateSalesRep(Permission p)
    {
        if (!IsCrmOrWorkspacePermission(p) || IsRepExcludedPermission(p))
            return (false, null);

        if (
            p.Action.Equals("read", StringComparison.OrdinalIgnoreCase)
            && (
                p.Resource.Equals("crm.accounts", StringComparison.OrdinalIgnoreCase)
                || p.Resource.Equals("crm.contacts", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return (true, RecordScopeNames.Team);
        }

        return (true, RecordScopeNames.Own);
    }

    private static (bool Included, string? RecordScope) ResolveTeamSalesRep(Permission p)
    {
        if (!IsCrmOrWorkspacePermission(p) || IsRepExcludedPermission(p))
            return (false, null);

        var isReadAction =
            p.Action.Equals("read", StringComparison.OrdinalIgnoreCase)
            || p.Action.Equals("view", StringComparison.OrdinalIgnoreCase);
        return (true, isReadAction ? RecordScopeNames.Team : RecordScopeNames.Own);
    }

    private static (bool Included, string? RecordScope) ResolveSalesManager(Permission p)
    {
        if (!IsCrmOrWorkspacePermission(p))
            return (false, null);

        if (
            p.Resource.Equals("crm.settings", StringComparison.OrdinalIgnoreCase)
            || p.Resource.Equals("crm.workflow_roles", StringComparison.OrdinalIgnoreCase)
            || p.Resource.Equals("crm.grants", StringComparison.OrdinalIgnoreCase)
            || (
                p.Resource.Equals("crm.pipelines", StringComparison.OrdinalIgnoreCase)
                && (
                    p.Action.Equals("manage", StringComparison.OrdinalIgnoreCase)
                    || p.Action.Equals("restricted.override", StringComparison.OrdinalIgnoreCase)
                )
            )
        )
        {
            return (false, null);
        }

        return (true, RecordScopeNames.ManagedTeams);
    }

    private static (bool Included, string? RecordScope) ResolveExecutiveViewer(Permission p)
    {
        if (string.Equals(p.Resource, "workspaces.crm.access", StringComparison.OrdinalIgnoreCase))
            return (true, null);

        if (!p.Resource.StartsWith("crm.", StringComparison.OrdinalIgnoreCase))
            return (false, null);

        var isAllowedAction =
            p.Action.Equals("read", StringComparison.OrdinalIgnoreCase)
            || p.Action.Equals("view", StringComparison.OrdinalIgnoreCase)
            || p.Action.Equals("export", StringComparison.OrdinalIgnoreCase)
            || p.Action.Equals("decide", StringComparison.OrdinalIgnoreCase);

        return isAllowedAction ? (true, RecordScopeNames.TenantAll) : (false, null);
    }

    private static (bool Included, string? RecordScope) ResolveCrmOpsAdmin(Permission p) =>
        IsCrmOrWorkspacePermission(p) ? (true, RecordScopeNames.TenantAll) : (false, null);
}

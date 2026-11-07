using CRM.Application.DTOs.Catalogs;
namespace CRM.Application.Common;
/// <summary>
/// Represents CrmGovernanceCatalog role definitions in the CRM module.
/// </summary>
public static partial class CrmGovernanceCatalog
{
    private static IReadOnlyList<CrmScopedRoleCatalogItemDto> GetDefaultScopedRoles() =>
            [
                new(
                    "pipe-role-deal-desk",
                    "pipe_role:deal_desk",
                    "Deal Desk Approver",
                    "معتمد مكتب الصفقات",
                    "First-line commercial deal desk queue approving standard discounts and mid-tier deal transitions.",
                    "مكتب مراجعة واعتماد الصفقات التجارية للخصومات القياسية وانتقالات المراحل المتوسطة.",
                    [
                        "crm.opportunities.read",
                        "crm.opportunities.stage",
                        "crm.opportunities.stage.override",
                    ],
                    250000m,
                    "pipe_role:commercial_director",
                    "blue"
                ),
                new(
                    "pipe-role-commercial-director",
                    "pipe_role:commercial_director",
                    "Commercial Director Sign-Off",
                    "اعتماد المدير التجاري",
                    "Executive commercial sign-off queue for enterprise sponsorships and high-value stage gates.",
                    "اعتماد المدير التجاري للصفقات المؤسسية والرعايات الكبرى وبوابات المراحل الحرجة.",
                    [
                        "crm.opportunities.read",
                        "crm.opportunities.stage",
                        "crm.opportunities.stage.override",
                        "crm.opportunities.close",
                        "crm.workflow_roles.manage",
                    ],
                    1000000m,
                    "pipe_role:sponsorship_board",
                    "indigo"
                ),
                new(
                    "pipe-role-sponsorship-board",
                    "pipe_role:sponsorship_board",
                    "Executive Sponsorship Committee",
                    "لجنة الرعايات التنفيذية",
                    "Board-level approval committee for flagship stadium naming rights and strategic B2B partnerships.",
                    "لجنة الاعتماد التنفيذي العليا لحقوق تسمية الملاعب والشراكات الاستراتيجية الكبرى.",
                    [
                        "crm.opportunities.read",
                        "crm.opportunities.stage.override",
                        "crm.opportunities.close",
                        "crm.opportunities.reopen",
                    ],
                    null,
                    null,
                    "violet"
                ),
                new(
                    "pipe-role-finance-gatekeeper",
                    "pipe_role:finance_gatekeeper",
                    "Finance & Revenue Gatekeeper",
                    "بوابة المراجعة المالية",
                    "Validates payment schedules, multi-currency FX locks, credit exposure, and margin thresholds.",
                    "يدقق جداول الدفعات وتثبيت أسعار الصرف والائتمان وهوامش الربح قبل الإغلاق.",
                    [
                        "crm.opportunities.read",
                        "crm.opportunities.stage.override",
                        "crm.reports.read",
                    ],
                    500000m,
                    "pipe_role:commercial_director",
                    "emerald"
                ),
                new(
                    "pipe-role-legal-reviewer",
                    "pipe_role:legal_reviewer",
                    "Legal & Contract Counsel",
                    "المراجع القانوني للعقود",
                    "Reviews sponsorship contract redlines, regulatory clauses, and intellectual property terms.",
                    "يراجع مسودات العقود والبنود القانونية وحقوق الملكية الفكرية.",
                    ["crm.opportunities.read", "crm.opportunities.stage", "crm.accounts.read"],
                    null,
                    "pipe_role:commercial_director",
                    "amber"
                ),
                new(
                    "pipe-role-venue-ops-lead",
                    "pipe_role:venue_ops_lead",
                    "Venue & Stadium Inventory Lead",
                    "مسؤول جاهزية المنشآت",
                    "Confirms stadium pitch availability, LED perimeter slots, and hospitality box inventory.",
                    "يؤكد إتاحة الملاعب وشاشات الإعلانات والمقصورات قبل تثبيت الحجز التجاري.",
                    ["crm.opportunities.read", "crm.opportunities.stage"],
                    null,
                    "pipe_role:deal_desk",
                    "cyan"
                ),
                new(
                    "pipe-role-academy-director",
                    "pipe_role:academy_director",
                    "Academy Technical Director",
                    "المدير الفني للأكاديمية",
                    "Approves B2B youth academy cohorts, scholarship allocations, and technical training packages.",
                    "يعتمد دفعات الأكاديمية للشركات ومقاعد المنح الرياضية وبرامج التدريب الفني.",
                    ["crm.leads.read", "crm.opportunities.read", "crm.opportunities.stage"],
                    null,
                    "pipe_role:commercial_director",
                    "teal"
                ),
        ];

    private static IReadOnlyList<CrmBuyingCommitteeRoleOptionDto> GetDefaultBuyingCommitteeRoles() =>
            [
                new("DecisionMaker", "Decision Maker", "صانع القرار"),
                new("ExecutiveSponsor", "Executive Sponsor", "الراعي التنفيذي"),
                new("BudgetHolder", "Budget Holder / CFO", "مالك الميزانية"),
                new("TechnicalEvaluator", "Technical Evaluator", "المقيّم الفني"),
                new("LegalProcurement", "Legal & Procurement", "الشؤون القانونية والمشتريات"),
                new("Champion", "Internal Champion", "الداعم الداخلي"),
            ];
}

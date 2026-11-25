using System.Text.Json;
using Core.Application.Common;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Builds the canonical SCRIPE internal tenant CRM pipeline governance configuration JSON,
/// binding <c>pipe_role:*</c> queues to seeded SCRIPE internal staff personas while preserving
/// existing custom fields, buying committee roles, loss reasons, and activity types.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static readonly string LegacyScripeDevGovernanceConfigJson =
        """
        {"customFields":[{"id":"cf-scripe-opp-rollout-sites","entityTypeKey":"crm.opportunity","key":"deployment_site_count","labelEn":"Target Deployment Sites","labelAr":"عدد الفروع المستهدفة","valueType":"Number","isRequired":false,"defaultStageGateKey":"default.proposal","createdAtIso":"2026-01-01T00:00:00.000Z"},{"id":"cf-scripe-opp-msa-ref","entityTypeKey":"crm.opportunity","key":"msa_contract_reference","labelEn":"MSA / Legal Reference ID","labelAr":"رقم مرجع الاتفاقية القانونية","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.negotiation","createdAtIso":"2026-01-01T00:00:00.000Z"}],"crmRoles":[{"id":"pipe-role-deal-desk","key":"pipe_role:deal_desk","nameEn":"SCRIPE Deal Desk Approver","nameAr":"معتمد مكتب صفقات سكرايب","descriptionEn":"Reviews EGP pricing tiers, multi-branch discounts, and SLA commitments.","descriptionAr":"يراجع خطط التسعير بالجنيه المصري وخصومات الفروع المتعددة ومستويات الخدمة.","memberNames":["Nourhan Zaki","Karim El-Naggar"],"maxApprovalThresholdAmount":500000,"backupRoleKey":"pipe_role:commercial_director","color":"blue","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override"],"isSystem":true},{"id":"pipe-role-commercial-director","key":"pipe_role:commercial_director","nameEn":"SCRIPE Commercial Director Sign-Off","nameAr":"اعتماد المدير التجاري - سكرايب","descriptionEn":"Executive commercial sign-off for enterprise club rollouts and federation deals.","descriptionAr":"الاعتماد التجاري التنفيذي لعقود الأندية الكبرى والاتحادات الرياضية.","memberNames":["Karim El-Naggar","SCRIPE Admin"],"maxApprovalThresholdAmount":2000000,"backupRoleKey":null,"color":"indigo","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override","crm.opportunities.close","crm.workflow_roles.manage"],"isSystem":true}],"buyingCommitteeRoles":[{"key":"DecisionMaker","labelEn":"Club / Federation Decision Maker","labelAr":"صانع القرار","isSystem":true},{"key":"ExecutiveSponsor","labelEn":"Board / Executive Sponsor","labelAr":"الراعي التنفيذي","isSystem":true},{"key":"TechnicalEvaluator","labelEn":"IT & Ops Evaluator","labelAr":"المقيّم التقني والتشغيلي","isSystem":true}],"configuredLossReasons":[{"code":"TIMING_DEFERRED","labelEn":"Timing / Budget Cycle Deferred","labelAr":"تأجيل التوقيت أو دورة الميزانية"},{"code":"SCOPE_MISMATCH","labelEn":"Scope / Facility Fit Mismatch","labelAr":"عدم ملاءمة النطاق"},{"code":"COMPETITOR","labelEn":"Lost to Competing System","labelAr":"خسارة لصالح نظام منافس"},{"code":"PRICING","labelEn":"Commercial Terms / Pricing","labelAr":"التسعير أو الشروط التجارية"}],"configuredActivityTypes":[{"code":"Note","labelEn":"Note","labelAr":"ملاحظة"},{"code":"CallLog","labelEn":"Call Log","labelAr":"سجل مكالمة"},{"code":"MeetingLog","labelEn":"Demo / Meeting Log","labelAr":"سجل عرض أو اجتماع"}]}
        """.Trim();

    private static bool ShouldUpgradeScripeGovernanceConfig(
        string? existingJson,
        string defaultGovernanceJson
    ) =>
        string.IsNullOrWhiteSpace(existingJson)
        || string.Equals(existingJson, defaultGovernanceJson, StringComparison.Ordinal)
        || string.Equals(
            existingJson,
            LegacyScripeDevGovernanceConfigJson,
            StringComparison.Ordinal
        );

    private static string BuildScripeDevGovernanceConfigJson() =>
        JsonSerializer.Serialize(
            new
            {
                customFields = new object[]
                {
                    new
                    {
                        id = "cf-scripe-opp-rollout-sites",
                        entityTypeKey = "crm.opportunity",
                        key = "deployment_site_count",
                        labelEn = "Target Deployment Sites",
                        labelAr = "عدد الفروع المستهدفة",
                        valueType = "Number",
                        isRequired = false,
                        defaultStageGateKey = "default.proposal",
                        createdAtIso = "2026-01-01T00:00:00.000Z",
                    },
                    new
                    {
                        id = "cf-scripe-opp-msa-ref",
                        entityTypeKey = "crm.opportunity",
                        key = "msa_contract_reference",
                        labelEn = "MSA / Legal Reference ID",
                        labelAr = "رقم مرجع الاتفاقية القانونية",
                        valueType = "Text",
                        isRequired = false,
                        defaultStageGateKey = "default.negotiation",
                        createdAtIso = "2026-01-01T00:00:00.000Z",
                    },
                },
                crmRoles = new object[]
                {
                    new
                    {
                        id = "pipe-role-deal-desk",
                        key = "pipe_role:deal_desk",
                        nameEn = "SCRIPE Deal Desk Approver",
                        nameAr = "معتمد مكتب صفقات سكرايب",
                        descriptionEn = "Reviews EGP pricing tiers, multi-branch discounts, and SLA commitments.",
                        descriptionAr = "يراجع خطط التسعير بالجنيه المصري وخصومات الفروع المتعددة ومستويات الخدمة.",
                        memberNames = new[] { "Nourhan Zaki", "Farida Hassan" },
                        maxApprovalThresholdAmount = (decimal?)500000m,
                        backupRoleKey = (string?)"pipe_role:commercial_director",
                        color = "blue",
                        permissions = new[]
                        {
                            "crm.opportunities.read",
                            "crm.opportunities.stage",
                            "crm.opportunities.stage.override",
                        },
                        isSystem = true,
                    },
                    new
                    {
                        id = "pipe-role-commercial-director",
                        key = "pipe_role:commercial_director",
                        nameEn = "SCRIPE Commercial Director Sign-Off",
                        nameAr = "اعتماد المدير التجاري - سكرايب",
                        descriptionEn = "Executive commercial sign-off for enterprise club rollouts and federation deals.",
                        descriptionAr = "الاعتماد التجاري التنفيذي لعقود الأندية الكبرى والاتحادات الرياضية.",
                        memberNames = new[] { "Karim El-Naggar" },
                        maxApprovalThresholdAmount = (decimal?)2000000m,
                        backupRoleKey = (string?)"pipe_role:sponsorship_board",
                        color = "indigo",
                        permissions = new[]
                        {
                            "crm.opportunities.read",
                            "crm.opportunities.stage",
                            "crm.opportunities.stage.override",
                            "crm.opportunities.close",
                            "crm.workflow_roles.manage",
                        },
                        isSystem = true,
                    },
                    new
                    {
                        id = "pipe-role-sponsorship-board",
                        key = "pipe_role:sponsorship_board",
                        nameEn = "Executive Sponsorship Committee",
                        nameAr = "لجنة الرعايات التنفيذية",
                        descriptionEn = "Board-level executive approval for flagship enterprise rollouts and strategic partnerships.",
                        descriptionAr = "لجنة الاعتماد التنفيذي العليا للعقود المؤسسية الكبرى والشراكات الاستراتيجية.",
                        memberNames = new[] { "Hossam El-Shafei" },
                        maxApprovalThresholdAmount = (decimal?)null,
                        backupRoleKey = (string?)null,
                        color = "violet",
                        permissions = new[]
                        {
                            "crm.opportunities.read",
                            "crm.opportunities.stage.override",
                            "crm.opportunities.close",
                            "crm.opportunities.reopen",
                        },
                        isSystem = true,
                    },
                    new
                    {
                        id = "pipe-role-finance-gatekeeper",
                        key = "pipe_role:finance_gatekeeper",
                        nameEn = "Finance & Revenue Gatekeeper",
                        nameAr = "بوابة المراجعة المالية",
                        descriptionEn = "Validates payment schedules, multi-currency FX locks, credit exposure, and margin thresholds.",
                        descriptionAr = "يدقق جداول الدفعات وتثبيت أسعار الصرف والائتمان وهوامش الربح قبل الإغلاق.",
                        memberNames = new[] { "Rania El-Masry" },
                        maxApprovalThresholdAmount = (decimal?)500000m,
                        backupRoleKey = (string?)"pipe_role:commercial_director",
                        color = "emerald",
                        permissions = new[]
                        {
                            "crm.opportunities.read",
                            "crm.opportunities.stage.override",
                            "crm.reports.read",
                        },
                        isSystem = true,
                    },
                    new
                    {
                        id = "pipe-role-legal-reviewer",
                        key = "pipe_role:legal_reviewer",
                        nameEn = "Legal & Contract Counsel",
                        nameAr = "المراجع القانوني للعقود",
                        descriptionEn = "Reviews MSA redlines, PDPL/GDPR data-processing addenda, and intellectual property terms.",
                        descriptionAr = "يراجع مسودات العقود والبنود القانونية وحماية البيانات وحقوق الملكية الفكرية.",
                        memberNames = new[] { "Yasmine Mansour" },
                        maxApprovalThresholdAmount = (decimal?)null,
                        backupRoleKey = (string?)"pipe_role:commercial_director",
                        color = "amber",
                        permissions = new[]
                        {
                            "crm.opportunities.read",
                            "crm.opportunities.stage",
                            "crm.accounts.read",
                        },
                        isSystem = true,
                    },
                    new
                    {
                        id = "pipe-role-venue-ops-lead",
                        key = "pipe_role:venue_ops_lead",
                        nameEn = "Venue & Stadium Inventory Lead",
                        nameAr = "مسؤول جاهزية المنشآت",
                        descriptionEn = "Confirms showcase arena availability, pitch capacity, and technical rollout readiness.",
                        descriptionAr = "يؤكد جاهزية المنشآت والملاعب وسعة ساحة العرض قبل تثبيت العقود.",
                        memberNames = new[] { "Mostafa Hamed" },
                        maxApprovalThresholdAmount = (decimal?)null,
                        backupRoleKey = (string?)"pipe_role:deal_desk",
                        color = "cyan",
                        permissions = new[]
                        {
                            "crm.opportunities.read",
                            "crm.opportunities.stage",
                        },
                        isSystem = true,
                    },
                    new
                    {
                        id = "pipe-role-academy-director",
                        key = "pipe_role:academy_director",
                        nameEn = "Academy Technical Director",
                        nameAr = "المدير الفني للأكاديمية",
                        descriptionEn = "Approves B2B academy cohorts when enabled on downstream customer editions.",
                        descriptionAr = "يعتمد دفعات الأكاديمية للشركات عند تفعيل الوحدة على باقات العملاء.",
                        memberNames = Array.Empty<string>(),
                        maxApprovalThresholdAmount = (decimal?)null,
                        backupRoleKey = (string?)"pipe_role:commercial_director",
                        color = "teal",
                        permissions = new[]
                        {
                            "crm.leads.read",
                            "crm.opportunities.read",
                            "crm.opportunities.stage",
                        },
                        isSystem = true,
                    },
                },
                buyingCommitteeRoles = new object[]
                {
                    new
                    {
                        key = "DecisionMaker",
                        labelEn = "Club / Federation Decision Maker",
                        labelAr = "صانع القرار",
                        isSystem = true,
                    },
                    new
                    {
                        key = "ExecutiveSponsor",
                        labelEn = "Board / Executive Sponsor",
                        labelAr = "الراعي التنفيذي",
                        isSystem = true,
                    },
                    new
                    {
                        key = "TechnicalEvaluator",
                        labelEn = "IT & Ops Evaluator",
                        labelAr = "المقيّم التقني والتشغيلي",
                        isSystem = true,
                    },
                },
                configuredLossReasons = new object[]
                {
                    new
                    {
                        code = "TIMING_DEFERRED",
                        labelEn = "Timing / Budget Cycle Deferred",
                        labelAr = "تأجيل التوقيت أو دورة الميزانية",
                    },
                    new
                    {
                        code = "SCOPE_MISMATCH",
                        labelEn = "Scope / Facility Fit Mismatch",
                        labelAr = "عدم ملاءمة النطاق",
                    },
                    new
                    {
                        code = "COMPETITOR",
                        labelEn = "Lost to Competing System",
                        labelAr = "خسارة لصالح نظام منافس",
                    },
                    new
                    {
                        code = "PRICING",
                        labelEn = "Commercial Terms / Pricing",
                        labelAr = "التسعير أو الشروط التجارية",
                    },
                },
                configuredActivityTypes = new object[]
                {
                    new
                    {
                        code = "Note",
                        labelEn = "Note",
                        labelAr = "ملاحظة",
                    },
                    new
                    {
                        code = "CallLog",
                        labelEn = "Call Log",
                        labelAr = "سجل مكالمة",
                    },
                    new
                    {
                        code = "MeetingLog",
                        labelEn = "Demo / Meeting Log",
                        labelAr = "سجل عرض أو اجتماع",
                    },
                },
            }
        );
}

using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Arab Contractors FC opportunities, sales activities, and governance seed builders.
/// </summary>
internal static class ArabContractorsOpportunitySeedBuilder
{
    public static async Task SeedOpportunitiesAndActivitiesAsync(
        CRMDbContext context,
        CrmPipeline pipeline,
        Guid tenantId,
        Guid adminUserId,
        Guid account1Id,
        Guid orgParty1Id,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);
        var discoveryStage = stagesByKey["default.discovery"];
        var proposalStage = stagesByKey["default.proposal"];
        var negotiationStage = stagesByKey["default.negotiation"];

        var opp1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp1Id,
                    TenantId = tenantId,
                    AccountId = account1Id,
                    PartyId = orgParty1Id,
                    Title = "Arab Contractors Kit & Academy Apparel Partnership",
                    DealKind = DealKind.NewBusiness,
                    PipelineId = pipeline.Id,
                    StageId = negotiationStage.Id,
                    StageKey = negotiationStage.StageKey,
                    StageLabelEnSnapshot = negotiationStage.LabelEn,
                    StageLabelArSnapshot = negotiationStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 620000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddDays(18),
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-14),
                    ModifiedAt = utcNow.AddDays(-1),
                },
                ct
            );
        }

        var opp2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 2);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp2Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp2Id,
                    TenantId = tenantId,
                    AccountId = account1Id,
                    PartyId = orgParty1Id,
                    Title = "Othman Stadium VIP Hospitality Box Annual Lease",
                    DealKind = DealKind.Expansion,
                    PipelineId = pipeline.Id,
                    StageId = proposalStage.Id,
                    StageKey = proposalStage.StageKey,
                    StageLabelEnSnapshot = proposalStage.LabelEn,
                    StageLabelArSnapshot = proposalStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 340000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddDays(30),
                    OwnerUserId = DevSeedConstants.ArabContractorsCrmSalesRepAdminId,
                    CreatedAt = utcNow.AddDays(-8),
                    ModifiedAt = utcNow.AddDays(-2),
                },
                ct
            );
        }

        var opp3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 3);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp3Id, ct))
        {
            await context.Opportunities.AddAsync(
                new CrmOpportunity
                {
                    Id = opp3Id,
                    TenantId = tenantId,
                    Title = "5th Settlement Padel Corporate Tournament Series",
                    DealKind = DealKind.NewBusiness,
                    PipelineId = pipeline.Id,
                    StageId = discoveryStage.Id,
                    StageKey = discoveryStage.StageKey,
                    StageLabelEnSnapshot = discoveryStage.LabelEn,
                    StageLabelArSnapshot = discoveryStage.LabelAr,
                    PipelineVersionSnapshot = 1,
                    Status = OpportunityStatus.Open,
                    EstimatedAmount = 150000m,
                    CurrencyCode = "EGP",
                    TargetCloseDate = utcNow.AddDays(45),
                    OwnerUserId = adminUserId,
                    CreatedAt = utcNow.AddDays(-3),
                    ModifiedAt = utcNow.AddDays(-1),
                },
                ct
            );
        }

        var act1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 1);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act1Id, ct))
        {
            await context.SalesActivities.AddAsync(
                new CrmSalesActivity
                {
                    Id = act1Id,
                    TenantId = tenantId,
                    OpportunityId = opp1Id,
                    AccountId = account1Id,
                    ActivityKind = SalesActivityKind.MeetingLog,
                    Summary = "Kit Sizing & Stadium Branding Walkthrough with Coach Ahmed Hassan",
                    BodyText =
                        "Reviewed U-19 and first-team kit quantities and Othman Ahmed Othman Stadium LED inventory.",
                    ContainsPii = false,
                    ActorUserId = adminUserId,
                    ActorDisplaySnapshot = "Mohsen Salah",
                    OccurredAtUtc = utcNow.AddDays(-2),
                    IsActive = true,
                },
                ct
            );
        }
    }

    public static string BuildGovernanceConfigJson() =>
        """
            {"customFields":[{"id":"cf-crm-opp-procurement-ref","entityTypeKey":"crm.opportunity","key":"procurement_reference_code","labelEn":"Procurement / Tender Reference ID","labelAr":"رقم مرجع المناقصة / المشتريات","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.proposal","createdAtIso":"2026-01-01T00:00:00.000Z"},{"id":"cf-crm-opp-legal-signoff","entityTypeKey":"crm.opportunity","key":"legal_review_ticket","labelEn":"Legal Contract Review Ticket","labelAr":"تذكرة المراجعة القانونية للعقد","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.negotiation","createdAtIso":"2026-01-01T00:00:00.000Z"}],"crmRoles":[{"id":"pipe-role-deal-desk","key":"pipe_role:deal_desk","nameEn":"Deal Desk Approver","nameAr":"معتمد مكتب الصفقات","descriptionEn":"First-line commercial deal desk queue approving standard discounts and mid-tier deal transitions.","descriptionAr":"مكتب مراجعة واعتماد الصفقات التجارية للخصومات القياسية وانتقالات المراحل المتوسطة.","memberNames":["Mohsen Salah","Sherif El-Khashab"],"maxApprovalThresholdAmount":250000,"backupRoleKey":"pipe_role:commercial_director","color":"blue","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override"],"isSystem":true},{"id":"pipe-role-commercial-director","key":"pipe_role:commercial_director","nameEn":"Commercial Director Sign-Off","nameAr":"اعتماد المدير التجاري","descriptionEn":"Executive commercial sign-off queue for enterprise sponsorships and high-value stage gates.","descriptionAr":"اعتماد المدير التجاري للصفقات المؤسسية والرعايات الكبرى وبوابات المراحل الحرجة.","memberNames":["Mohsen Salah"],"maxApprovalThresholdAmount":1000000,"backupRoleKey":"pipe_role:sponsorship_board","color":"indigo","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override","crm.opportunities.close","crm.workflow_roles.manage"],"isSystem":true},{"id":"pipe-role-sponsorship-board","key":"pipe_role:sponsorship_board","nameEn":"Executive Sponsorship Committee","nameAr":"لجنة الرعايات التنفيذية","descriptionEn":"Board-level approval committee for flagship stadium naming rights and strategic B2B partnerships.","descriptionAr":"لجنة الاعتماد التنفيذي العليا لحقوق تسمية الملاعب والشراكات الاستراتيجية الكبرى.","memberNames":["Mohsen Salah","Tarek El-Ashry"],"maxApprovalThresholdAmount":null,"backupRoleKey":null,"color":"violet","permissions":["crm.opportunities.read","crm.opportunities.stage.override","crm.opportunities.close","crm.opportunities.reopen"],"isSystem":true},{"id":"pipe-role-finance-gatekeeper","key":"pipe_role:finance_gatekeeper","nameEn":"Finance & Revenue Gatekeeper","nameAr":"بوابة المراجعة المالية","descriptionEn":"Validates payment schedules, multi-currency FX locks, credit exposure, and margin thresholds.","descriptionAr":"يدقق جداول الدفعات وتثبيت أسعار الصرف والائتمان وهوامش الربح قبل الإغلاق.","memberNames":["Omar Gamal"],"maxApprovalThresholdAmount":500000,"backupRoleKey":"pipe_role:commercial_director","color":"emerald","permissions":["crm.opportunities.read","crm.opportunities.stage.override","crm.reports.read"],"isSystem":true},{"id":"pipe-role-legal-reviewer","key":"pipe_role:legal_reviewer","nameEn":"Legal & Contract Counsel","nameAr":"المراجع القانوني للعقود","descriptionEn":"Reviews sponsorship contract redlines, regulatory clauses, and intellectual property terms.","descriptionAr":"يراجع مسودات العقود والبنود القانونية وحقوق الملكية الفكرية.","memberNames":["Hatem Soliman"],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:commercial_director","color":"amber","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.accounts.read"],"isSystem":true},{"id":"pipe-role-venue-ops-lead","key":"pipe_role:venue_ops_lead","nameEn":"Venue & Stadium Inventory Lead","nameAr":"مسؤول جاهزية المنشآت","descriptionEn":"Confirms stadium pitch availability, LED perimeter slots, and hospitality box inventory.","descriptionAr":"يؤكد إتاحة الملاعب وشاشات الإعلانات والمقصورات قبل تثبيت الحجز التجاري.","memberNames":["Karim Mustafa"],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:deal_desk","color":"cyan","permissions":["crm.opportunities.read","crm.opportunities.stage"],"isSystem":true},{"id":"pipe-role-academy-director","key":"pipe_role:academy_director","nameEn":"Academy Technical Director","nameAr":"المدير الفني للأكاديمية","descriptionEn":"Approves B2B youth academy cohorts, scholarship allocations, and technical training packages.","descriptionAr":"يعتمد دفعات الأكاديمية للشركات ومقاعد المنح الرياضية وبرامج التدريب الفني.","memberNames":["Ahmed Hassan"],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:commercial_director","color":"teal","permissions":["crm.leads.read","crm.opportunities.read","crm.opportunities.stage"],"isSystem":true}],"buyingCommitteeRoles":[{"key":"DecisionMaker","labelEn":"Decision Maker","labelAr":"صانع القرار","isSystem":true},{"key":"ExecutiveSponsor","labelEn":"Executive Sponsor","labelAr":"الراعي التنفيذي","isSystem":true},{"key":"BudgetHolder","labelEn":"Budget Holder / CFO","labelAr":"مالك الميزانية","isSystem":true},{"key":"TechnicalEvaluator","labelEn":"Technical Evaluator","labelAr":"المقيّم الفني","isSystem":true},{"key":"LegalProcurement","labelEn":"Legal & Procurement","labelAr":"الشؤون القانونية والمشتريات","isSystem":true},{"key":"Champion","labelEn":"Internal Champion","labelAr":"الداعم الداخلي","isSystem":true}],"configuredLossReasons":[{"code":"budget_cut","labelEn":"Budget Cut / Freeze","labelAr":"تخفيض أو تجميد الميزانية"},{"code":"competitor","labelEn":"Lost to Competitor","labelAr":"خسارة لصالح منافس"},{"code":"pricing","labelEn":"Pricing / Commercial Terms","labelAr":"التسعير أو الشروط التجارية"},{"code":"timing","labelEn":"Timing / Postponed","labelAr":"التوقيت أو التأجيل"},{"code":"feature_gap","labelEn":"Capability / Feature Gap","labelAr":"فجوة في المتطلبات الفنية"},{"code":"no_decision","labelEn":"No Decision / Stalled","labelAr":"عدم اتخاذ قرار"},{"code":"other","labelEn":"Other","labelAr":"سبب آخر"}],"configuredActivityTypes":[{"code":"Note","labelEn":"Note","labelAr":"ملاحظة"},{"code":"CallLog","labelEn":"Call Log","labelAr":"سجل مكالمة"},{"code":"MeetingLog","labelEn":"Meeting Log","labelAr":"سجل اجتماع"},{"code":"SiteVisit","labelEn":"Venue / Pitch Site Visit","labelAr":"زيارة ميدانية للمنشأة"}]}
            """;
}

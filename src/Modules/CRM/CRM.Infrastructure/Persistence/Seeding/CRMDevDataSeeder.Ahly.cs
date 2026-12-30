using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Al-Ahly demo tenant orchestration and governance config for <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task SeedAhlyCrmDataAsync(
        CRMDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var userId = DevSeedConstants.AhlySuperUserId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context
            .Pipelines.IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
        {
            logger.LogWarning(
                "Default pipeline for tenant {TenantId} not found, skipping opportunity seed.",
                tenantId
            );
            return;
        }

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);

        // 0. AL-AHLY DEMO TENANT GOVERNANCE & PIPELINE ROLE PERSONAS
        var ahlySettings = await context
            .TenantSettings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);
        if (ahlySettings == null)
        {
            await context.TenantSettings.AddAsync(
                new CrmTenantSettings
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmTenantSettings", 1),
                    TenantId = tenantId,
                    BaseCurrencyCode = "EGP",
                    DefaultDealCurrencyCode = "EGP",
                    AutoConvertAmountsToBase = true,
                    ShowDualCurrencyBadges = true,
                    StageGateStrictness = "strict",
                    RequireVerifiedContactOnProposal = true,
                    RequireCloseNotesOnWin = true,
                    DefaultLeadSource = "Inbound",
                    SlaLeadResponseHours = 4,
                    StalledDealThresholdDays = 14,
                    CustomFieldsConfigJson = BuildAhlyDevGovernanceConfigJson(),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow,
                },
                ct
            );
        }
        else if (
            string.IsNullOrWhiteSpace(ahlySettings.CustomFieldsConfigJson)
            || !ahlySettings.CustomFieldsConfigJson.Contains(
                "Ahmed El-Shenawy",
                StringComparison.Ordinal
            )
        )
        {
            ahlySettings.CustomFieldsConfigJson = BuildAhlyDevGovernanceConfigJson();
            ahlySettings.AdvanceRowVersion();
        }

        // 1. COMMERCIAL ACCOUNTS & CONTACTS (Contacts Projections)
        var account1Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            1
        );
        if (
            !await context
                .AccountContactRefs.IgnoreQueryFilters()
                .AnyAsync(a => a.Id == account1Id, ct)
        )
        {
            await context.AccountContactRefs.AddAsync(
                new CrmAccountContactRef
                {
                    Id = account1Id,
                    TenantId = tenantId,
                    CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                    ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                    CommercialTierCode = "Enterprise",
                    PreferredCurrencyCode = "EGP",
                    OwnerUserId = userId,
                    CommercialNotes =
                        "Official kit & equipment partner for youth and senior divisions.",
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-1),
                },
                ct
            );

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "AccountContactRef",
                    CrmEntityId = account1Id,
                    CanonicalContactId = DevSeedConstants.VendorProSportContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-3),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-3),
                },
                ct
            );
        }

        var contact1Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmPersonContactRef",
            1
        );
        if (
            !await context
                .PersonContactRefs.IgnoreQueryFilters()
                .AnyAsync(c => c.Id == contact1Id, ct)
        )
        {
            await context.PersonContactRefs.AddAsync(
                new CrmPersonContactRef
                {
                    Id = contact1Id,
                    TenantId = tenantId,
                    PersonContactId = DevSeedConstants.CoachTarekContactId,
                    PrimaryAccountId = account1Id,
                    JobTitleSnapshot = "Technical Director",
                    DepartmentName = "Commercial Operations",
                    OwnerUserId = userId,
                    CommercialNotes =
                        "Key technical evaluator for commercial and sponsorship contracts.",
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-1),
                },
                ct
            );

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "PersonContactRef",
                    CrmEntityId = contact1Id,
                    CanonicalContactId = DevSeedConstants.CoachTarekContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-3),
                    CreatedAt = utcNow.AddMonths(-3),
                    ModifiedAt = utcNow.AddMonths(-3),
                },
                ct
            );
        }

        var contact2Id = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmPersonContactRef",
            2
        );
        if (
            !await context
                .PersonContactRefs.IgnoreQueryFilters()
                .AnyAsync(c => c.Id == contact2Id, ct)
        )
        {
            await context.PersonContactRefs.AddAsync(
                new CrmPersonContactRef
                {
                    Id = contact2Id,
                    TenantId = tenantId,
                    PersonContactId = DevSeedConstants.ParentFaroukContactId,
                    PrimaryAccountId = account1Id,
                    JobTitleSnapshot = "Managing Director",
                    DepartmentName = "Executive Board",
                    OwnerUserId = userId,
                    CommercialNotes = "Authorized signatory for commercial sponsorships.",
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddMonths(-1),
                },
                ct
            );
        }

        // 2. REALISTIC LEADS ACROSS 5 LIFECYCLE STATUSES
        var leadNewId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        var leadConvertedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 4);
        var convertedOppId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmOpportunity",
            1
        );

        await SeedAhlyLeadsAsync(
            context,
            tenantId,
            userId,
            utcNow,
            account1Id,
            contact1Id,
            leadNewId,
            leadConvertedId,
            convertedOppId,
            ct
        );

        await SeedAhlyOpenOpportunitiesAsync(
            context,
            tenantId,
            userId,
            utcNow,
            pipeline,
            stagesByKey,
            account1Id,
            leadConvertedId,
            convertedOppId,
            ct
        );

        await SeedAhlyClosedAndActivitiesAsync(
            context,
            tenantId,
            userId,
            utcNow,
            pipeline,
            stagesByKey,
            account1Id,
            leadNewId,
            convertedOppId,
            ct
        );
    }

    private static string BuildAhlyDevGovernanceConfigJson() =>
        """
            {"customFields":[{"id":"cf-crm-opp-procurement-ref","entityTypeKey":"crm.opportunity","key":"procurement_reference_code","labelEn":"Procurement / Tender Reference ID","labelAr":"رقم مرجع المناقصة / المشتريات","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.proposal","createdAtIso":"2026-01-01T00:00:00.000Z"},{"id":"cf-crm-opp-legal-signoff","entityTypeKey":"crm.opportunity","key":"legal_review_ticket","labelEn":"Legal Contract Review Ticket","labelAr":"تذكرة المراجعة القانونية للعقد","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.negotiation","createdAtIso":"2026-01-01T00:00:00.000Z"}],"crmRoles":[{"id":"pipe-role-deal-desk","key":"pipe_role:deal_desk","nameEn":"Deal Desk Approver","nameAr":"معتمد مكتب الصفقات","descriptionEn":"First-line commercial deal desk queue approving standard discounts and mid-tier deal transitions.","descriptionAr":"مكتب مراجعة واعتماد الصفقات التجارية للخصومات القياسية وانتقالات المراحل المتوسطة.","memberNames":["Ahmed El-Shenawy","Tarek Mansour"],"maxApprovalThresholdAmount":250000,"backupRoleKey":"pipe_role:commercial_director","color":"blue","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override"],"isSystem":true},{"id":"pipe-role-commercial-director","key":"pipe_role:commercial_director","nameEn":"Commercial Director Sign-Off","nameAr":"اعتماد المدير التجاري","descriptionEn":"Executive commercial sign-off queue for enterprise sponsorships and high-value stage gates.","descriptionAr":"اعتماد المدير التجاري للصفقات المؤسسية والرعايات الكبرى وبوابات المراحل الحرجة.","memberNames":["Seif Moustafa","Khaled Mortagy"],"maxApprovalThresholdAmount":1000000,"backupRoleKey":"pipe_role:sponsorship_board","color":"indigo","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override","crm.opportunities.close","crm.workflow_roles.manage"],"isSystem":true},{"id":"pipe-role-sponsorship-board","key":"pipe_role:sponsorship_board","nameEn":"Executive Sponsorship Committee","nameAr":"لجنة الرعايات التنفيذية","descriptionEn":"Board-level approval committee for flagship stadium naming rights and strategic B2B partnerships.","descriptionAr":"لجنة الاعتماد التنفيذي العليا لحقوق تسمية الملاعب والشراكات الاستراتيجية الكبرى.","memberNames":["Seif Moustafa","Mahmoud El-Khatib"],"maxApprovalThresholdAmount":null,"backupRoleKey":null,"color":"violet","permissions":["crm.opportunities.read","crm.opportunities.stage.override","crm.opportunities.close","crm.opportunities.reopen"],"isSystem":true},{"id":"pipe-role-finance-gatekeeper","key":"pipe_role:finance_gatekeeper","nameEn":"Finance & Revenue Gatekeeper","nameAr":"بوابة المراجعة المالية","descriptionEn":"Validates payment schedules, multi-currency FX locks, credit exposure, and margin thresholds.","descriptionAr":"يدقق جداول الدفعات وتثبيت أسعار الصرف والائتمان وهوامش الربح قبل الإغلاق.","memberNames":["Hossam Ghaly","Nadia Farouk"],"maxApprovalThresholdAmount":500000,"backupRoleKey":"pipe_role:commercial_director","color":"emerald","permissions":["crm.opportunities.read","crm.opportunities.stage.override","crm.reports.read"],"isSystem":true},{"id":"pipe-role-legal-reviewer","key":"pipe_role:legal_reviewer","nameEn":"Legal & Contract Counsel","nameAr":"المراجع القانوني للعقود","descriptionEn":"Reviews sponsorship contract redlines, regulatory clauses, and intellectual property terms.","descriptionAr":"يراجع مسودات العقود والبنود القانونية وحقوق الملكية الفكرية.","memberNames":["Dr. Mohamed Shawky"],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:commercial_director","color":"amber","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.accounts.read"],"isSystem":true},{"id":"pipe-role-venue-ops-lead","key":"pipe_role:venue_ops_lead","nameEn":"Venue & Stadium Inventory Lead","nameAr":"مسؤول جاهزية المنشآت","descriptionEn":"Confirms stadium pitch availability, LED perimeter slots, and hospitality box inventory.","descriptionAr":"يؤكد إتاحة الملاعب وشاشات الإعلانات والمقصورات قبل تثبيت الحجز التجاري.","memberNames":["Sayed Abdel-Hafiz"],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:deal_desk","color":"cyan","permissions":["crm.opportunities.read","crm.opportunities.stage"],"isSystem":true},{"id":"pipe-role-academy-director","key":"pipe_role:academy_director","nameEn":"Academy Technical Director","nameAr":"المدير الفني للأكاديمية","descriptionEn":"Approves B2B youth academy cohorts, scholarship allocations, and technical training packages.","descriptionAr":"يعتمد دفعات الأكاديمية للشركات ومقاعد المنح الرياضية وبرامج التدريب الفني.","memberNames":["Badr Rajab"],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:commercial_director","color":"teal","permissions":["crm.leads.read","crm.opportunities.read","crm.opportunities.stage"],"isSystem":true}],"buyingCommitteeRoles":[{"key":"DecisionMaker","labelEn":"Decision Maker","labelAr":"صانع القرار","isSystem":true},{"key":"ExecutiveSponsor","labelEn":"Executive Sponsor","labelAr":"الراعي التنفيذي","isSystem":true},{"key":"BudgetHolder","labelEn":"Budget Holder / CFO","labelAr":"مالك الميزانية","isSystem":true},{"key":"TechnicalEvaluator","labelEn":"Technical Evaluator","labelAr":"المقيّم الفني","isSystem":true},{"key":"LegalProcurement","labelEn":"Legal & Procurement","labelAr":"الشؤون القانونية والمشتريات","isSystem":true},{"key":"Champion","labelEn":"Internal Champion","labelAr":"الداعم الداخلي","isSystem":true}],"configuredLossReasons":[{"code":"budget_cut","labelEn":"Budget Cut / Freeze","labelAr":"تخفيض أو تجميد الميزانية"},{"code":"competitor","labelEn":"Lost to Competitor","labelAr":"خسارة لصالح منافس"},{"code":"pricing","labelEn":"Pricing / Commercial Terms","labelAr":"التسعير أو الشروط التجارية"},{"code":"timing","labelEn":"Timing / Postponed","labelAr":"التوقيت أو التأجيل"},{"code":"feature_gap","labelEn":"Capability / Feature Gap","labelAr":"فجوة في المتطلبات الفنية"},{"code":"no_decision","labelEn":"No Decision / Stalled","labelAr":"عدم اتخاذ قرار"},{"code":"other","labelEn":"Other","labelAr":"سبب آخر"}],"configuredActivityTypes":[{"code":"Note","labelEn":"Note","labelAr":"ملاحظة"},{"code":"CallLog","labelEn":"Call Log","labelAr":"سجل مكالمة"},{"code":"MeetingLog","labelEn":"Meeting Log","labelAr":"سجل اجتماع"},{"code":"SiteVisit","labelEn":"Venue / Pitch Site Visit","labelAr":"زيارة ميدانية للمنشأة"}]}
            """;
}

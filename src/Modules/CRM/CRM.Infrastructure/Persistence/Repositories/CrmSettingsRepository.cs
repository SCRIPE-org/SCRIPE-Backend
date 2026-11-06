using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for tenant-wide CRM settings and per-user CRM preference overrides.
/// </summary>
public class CrmSettingsRepository : ICrmSettingsRepository
{
    private readonly CRMDbContext _context;
    private bool _tablesEnsured;

    /// <summary>
    /// Initializes a new instance of CrmSettingsRepository.
    /// </summary>
    public CrmSettingsRepository(CRMDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Retrieves the tenant's CRM settings record, creating and persisting a canonical default if none exists yet.
    /// </summary>
    public async Task<CrmTenantSettings> GetOrCreateTenantSettingsAsync(Guid tenantId, CancellationToken ct = default)
    {
        await EnsureTablesIfNeededAsync(ct);

        var existing = await _context.TenantSettings
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);

        if (existing != null)
        {
            if (string.IsNullOrWhiteSpace(existing.CustomFieldsConfigJson))
            {
                existing.CustomFieldsConfigJson = BuildDefaultGovernanceConfigJson();
                try { await _context.SaveChangesAsync(ct); } catch { /* ignore concurrent update */ }
            }
            return existing;
        }

        var created = new CrmTenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BaseCurrencyCode = "SAR",
            DefaultDealCurrencyCode = "SAR",
            AutoConvertAmountsToBase = true,
            ShowDualCurrencyBadges = true,
            StageGateStrictness = "strict",
            RequireVerifiedPartyOnProposal = true,
            RequireCloseNotesOnWin = true,
            DefaultLeadSource = "Inbound",
            SlaLeadResponseHours = 4,
            StalledDealThresholdDays = 14,
            CustomFieldsConfigJson = BuildDefaultGovernanceConfigJson()
        };

        _context.TenantSettings.Add(created);
        try
        {
            await _context.SaveChangesAsync(ct);
            return created;
        }
        catch (DbUpdateException)
        {
            _context.Entry(created).State = EntityState.Detached;
            return await _context.TenantSettings
                .IgnoreQueryFilters()
                .FirstAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);
        }
    }

    /// <summary>
    /// Builds the canonical server-seeded JSON envelope for CRM Pipeline Roles (pipe_role:*), Buying Committee Roles, and Custom Fields.
    /// Production defaults contain empty memberNames[]; demo personas are seeded exclusively in CRMDevDataSeeder for AhlyTenantId.
    /// </summary>
    public static string BuildDefaultGovernanceConfigJson() =>
        """
        {"customFields":[{"id":"cf-crm-opp-procurement-ref","entityTypeKey":"crm.opportunity","key":"procurement_reference_code","labelEn":"Procurement / Tender Reference ID","labelAr":"رقم مرجع المناقصة / المشتريات","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.proposal","createdAtIso":"2026-01-01T00:00:00.000Z"},{"id":"cf-crm-opp-legal-signoff","entityTypeKey":"crm.opportunity","key":"legal_review_ticket","labelEn":"Legal Contract Review Ticket","labelAr":"تذكرة المراجعة القانونية للعقد","valueType":"Text","isRequired":false,"defaultStageGateKey":"default.negotiation","createdAtIso":"2026-01-01T00:00:00.000Z"}],"crmRoles":[{"id":"pipe-role-deal-desk","key":"pipe_role:deal_desk","nameEn":"Deal Desk Approver","nameAr":"معتمد مكتب الصفقات","descriptionEn":"First-line commercial deal desk queue approving standard discounts and mid-tier deal transitions.","descriptionAr":"مكتب مراجعة واعتماد الصفقات التجارية للخصومات القياسية وانتقالات المراحل المتوسطة.","memberNames":[],"maxApprovalThresholdAmount":250000,"backupRoleKey":"pipe_role:commercial_director","color":"blue","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override"],"isSystem":true},{"id":"pipe-role-commercial-director","key":"pipe_role:commercial_director","nameEn":"Commercial Director Sign-Off","nameAr":"اعتماد المدير التجاري","descriptionEn":"Executive commercial sign-off queue for enterprise sponsorships and high-value stage gates.","descriptionAr":"اعتماد المدير التجاري للصفقات المؤسسية والرعايات الكبرى وبوابات المراحل الحرجة.","memberNames":[],"maxApprovalThresholdAmount":1000000,"backupRoleKey":"pipe_role:sponsorship_board","color":"indigo","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.opportunities.stage.override","crm.opportunities.close","crm.workflow_roles.manage"],"isSystem":true},{"id":"pipe-role-sponsorship-board","key":"pipe_role:sponsorship_board","nameEn":"Executive Sponsorship Committee","nameAr":"لجنة الرعايات التنفيذية","descriptionEn":"Board-level approval committee for flagship stadium naming rights and strategic B2B partnerships.","descriptionAr":"لجنة الاعتماد التنفيذي العليا لحقوق تسمية الملاعب والشراكات الاستراتيجية الكبرى.","memberNames":[],"maxApprovalThresholdAmount":null,"backupRoleKey":null,"color":"violet","permissions":["crm.opportunities.read","crm.opportunities.stage.override","crm.opportunities.close","crm.opportunities.reopen"],"isSystem":true},{"id":"pipe-role-finance-gatekeeper","key":"pipe_role:finance_gatekeeper","nameEn":"Finance & Revenue Gatekeeper","nameAr":"بوابة المراجعة المالية","descriptionEn":"Validates payment schedules, multi-currency FX locks, credit exposure, and margin thresholds.","descriptionAr":"يدقق جداول الدفعات وتثبيت أسعار الصرف والائتمان وهوامش الربح قبل الإغلاق.","memberNames":[],"maxApprovalThresholdAmount":500000,"backupRoleKey":"pipe_role:commercial_director","color":"emerald","permissions":["crm.opportunities.read","crm.opportunities.stage.override","crm.reports.read"],"isSystem":true},{"id":"pipe-role-legal-reviewer","key":"pipe_role:legal_reviewer","nameEn":"Legal & Contract Counsel","nameAr":"المراجع القانوني للعقود","descriptionEn":"Reviews sponsorship contract redlines, regulatory clauses, and intellectual property terms.","descriptionAr":"يراجع مسودات العقود والبنود القانونية وحقوق الملكية الفكرية.","memberNames":[],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:commercial_director","color":"amber","permissions":["crm.opportunities.read","crm.opportunities.stage","crm.accounts.read"],"isSystem":true},{"id":"pipe-role-venue-ops-lead","key":"pipe_role:venue_ops_lead","nameEn":"Venue & Stadium Inventory Lead","nameAr":"مسؤول جاهزية المنشآت","descriptionEn":"Confirms stadium pitch availability, LED perimeter slots, and hospitality box inventory.","descriptionAr":"يؤكد إتاحة الملاعب وشاشات الإعلانات والمقصورات قبل تثبيت الحجز التجاري.","memberNames":[],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:deal_desk","color":"cyan","permissions":["crm.opportunities.read","crm.opportunities.stage"],"isSystem":true},{"id":"pipe-role-academy-director","key":"pipe_role:academy_director","nameEn":"Academy Technical Director","nameAr":"المدير الفني للأكاديمية","descriptionEn":"Approves B2B youth academy cohorts, scholarship allocations, and technical training packages.","descriptionAr":"يعتمد دفعات الأكاديمية للشركات ومقاعد المنح الرياضية وبرامج التدريب الفني.","memberNames":[],"maxApprovalThresholdAmount":null,"backupRoleKey":"pipe_role:commercial_director","color":"teal","permissions":["crm.leads.read","crm.opportunities.read","crm.opportunities.stage"],"isSystem":true}],"buyingCommitteeRoles":[{"key":"DecisionMaker","labelEn":"Decision Maker","labelAr":"صانع القرار","isSystem":true},{"key":"ExecutiveSponsor","labelEn":"Executive Sponsor","labelAr":"الراعي التنفيذي","isSystem":true},{"key":"BudgetHolder","labelEn":"Budget Holder / CFO","labelAr":"مالك الميزانية","isSystem":true},{"key":"TechnicalEvaluator","labelEn":"Technical Evaluator","labelAr":"المقيّم الفني","isSystem":true},{"key":"LegalProcurement","labelEn":"Legal & Procurement","labelAr":"الشؤون القانونية والمشتريات","isSystem":true},{"key":"Champion","labelEn":"Internal Champion","labelAr":"الداعم الداخلي","isSystem":true}],"configuredLossReasons":[{"code":"budget_cut","labelEn":"Budget Cut / Freeze","labelAr":"تخفيض أو تجميد الميزانية"},{"code":"competitor","labelEn":"Lost to Competitor","labelAr":"خسارة لصالح منافس"},{"code":"pricing","labelEn":"Pricing / Commercial Terms","labelAr":"التسعير أو الشروط التجارية"},{"code":"timing","labelEn":"Timing / Postponed","labelAr":"التوقيت أو التأجيل"},{"code":"feature_gap","labelEn":"Capability / Feature Gap","labelAr":"فجوة في المتطلبات الفنية"},{"code":"no_decision","labelEn":"No Decision / Stalled","labelAr":"عدم اتخاذ قرار"},{"code":"other","labelEn":"Other","labelAr":"سبب آخر"}],"configuredActivityTypes":[{"code":"Note","labelEn":"Note","labelAr":"ملاحظة"},{"code":"CallLog","labelEn":"Call Log","labelAr":"سجل مكالمة"},{"code":"MeetingLog","labelEn":"Meeting Log","labelAr":"سجل اجتماع"},{"code":"SiteVisit","labelEn":"Venue / Pitch Site Visit","labelAr":"زيارة ميدانية للمنشأة"}]}
        """;

    /// <summary>
    /// Retrieves the user's CRM preference overrides within the tenant, creating a default record if none exists yet.
    /// </summary>
    public async Task<CrmUserPreferenceSettings> GetOrCreateUserPreferencesAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default)
    {
        await EnsureTablesIfNeededAsync(ct);

        var existing = await _context.UserPreferences
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.UserId == userId && !p.IsDeleted, ct);

        if (existing != null)
        {
            return existing;
        }

        var created = new CrmUserPreferenceSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            OverrideCurrencyCode = null,
            DefaultDealViewMode = "Kanban",
            AutoConvertAmountsOverride = null,
            ShowDualCurrencyBadgesOverride = null,
            DailyDigestEnabled = true,
            StageMoveNotificationsEnabled = true
        };

        _context.UserPreferences.Add(created);
        try
        {
            await _context.SaveChangesAsync(ct);
            return created;
        }
        catch (DbUpdateException)
        {
            _context.Entry(created).State = EntityState.Detached;
            return await _context.UserPreferences
                .IgnoreQueryFilters()
                .FirstAsync(p => p.TenantId == tenantId && p.UserId == userId && !p.IsDeleted, ct);
        }
    }

    /// <summary>
    /// Persists updates to the tenant's CRM settings.
    /// </summary>
    public async Task UpdateTenantSettingsAsync(CrmTenantSettings settings, CancellationToken ct = default)
    {
        await EnsureTablesIfNeededAsync(ct);
        settings.AdvanceRowVersion();
        _context.TenantSettings.Update(settings);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            foreach (var entry in _context.ChangeTracker.Entries().ToList())
            {
                entry.State = EntityState.Detached;
            }
            var fresh = await _context.TenantSettings
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == settings.Id, ct);
            if (fresh != null)
            {
                fresh.BaseCurrencyCode = settings.BaseCurrencyCode;
                fresh.DefaultDealCurrencyCode = settings.DefaultDealCurrencyCode;
                fresh.AutoConvertAmountsToBase = settings.AutoConvertAmountsToBase;
                fresh.ShowDualCurrencyBadges = settings.ShowDualCurrencyBadges;
                fresh.AllowUserCurrencyOverride = settings.AllowUserCurrencyOverride;
                fresh.SnapshotExchangeRateOnDealCreation = settings.SnapshotExchangeRateOnDealCreation;
                fresh.StageGateStrictness = settings.StageGateStrictness;
                fresh.RequireVerifiedPartyOnProposal = settings.RequireVerifiedPartyOnProposal;
                fresh.RequireCloseNotesOnWin = settings.RequireCloseNotesOnWin;
                fresh.DefaultLeadSource = settings.DefaultLeadSource;
                fresh.SlaLeadResponseHours = settings.SlaLeadResponseHours;
                fresh.StalledDealThresholdDays = settings.StalledDealThresholdDays;
                fresh.DuplicateDetectionMode = settings.DuplicateDetectionMode;
                fresh.LeadAutoAssignmentRule = settings.LeadAutoAssignmentRule;
                fresh.EnableCatalogPricingQuoteHandoff = settings.EnableCatalogPricingQuoteHandoff;
                fresh.EnableVenueAcademyCommercialHandoff = settings.EnableVenueAcademyCommercialHandoff;
                fresh.AutoCreateWorkItemsOnStageMove = settings.AutoCreateWorkItemsOnStageMove;
                fresh.DefaultCommunicationChannel = settings.DefaultCommunicationChannel;
                fresh.AutoSyncPartyKernelOnConvert = settings.AutoSyncPartyKernelOnConvert;
                fresh.DefaultDealViewMode = settings.DefaultDealViewMode;
                fresh.DefaultPipelineCode = settings.DefaultPipelineCode;
                fresh.CardDensity = settings.CardDensity;
                fresh.CustomFieldsConfigJson = settings.CustomFieldsConfigJson;
                fresh.AdvanceRowVersion();
                _context.TenantSettings.Update(fresh);
                await _context.SaveChangesAsync(ct);
            }
        }
    }

    /// <summary>
    /// Persists updates to the user's CRM preference overrides.
    /// </summary>
    public async Task UpdateUserPreferencesAsync(CrmUserPreferenceSettings preferences, CancellationToken ct = default)
    {
        await EnsureTablesIfNeededAsync(ct);
        preferences.AdvanceRowVersion();
        _context.UserPreferences.Update(preferences);
        await _context.SaveChangesAsync(ct);
    }

    private async Task EnsureTablesIfNeededAsync(CancellationToken ct)
    {
        if (_tablesEnsured)
        {
            return;
        }

        await CRMModuleSeeder.EnsureSettingsTablesAsync(_context, null, ct);
        _tablesEnsured = true;
    }
}

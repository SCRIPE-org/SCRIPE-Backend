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
            StalledDealThresholdDays = 14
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

using Core.Application.Abstractions;
using Core.Application.Helpers;
using Core.Domain.ReferenceData;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// Pure EF Core repository implementation for tenant-wide CRM settings and per-user CRM preference overrides.
/// Read queries never execute DDL or persist rows; write methods perform idempotent upserts.
/// </summary>
public class CrmSettingsRepository : ICrmSettingsRepository
{
    private readonly CRMDbContext _context;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="CrmSettingsRepository"/>.
    /// </summary>
    /// <param name="context">The CRM database context.</param>
    /// <param name="tenantInfoResolver">Optional cross-module tenant metadata resolver for currency defaults.</param>
    public CrmSettingsRepository(
        CRMDbContext context,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _context = context;
        _tenantInfoResolver = tenantInfoResolver;
    }

    /// <summary>
    /// Retrieves the tenant's CRM settings record from the database, or returns a clean in-memory default if none exists yet.
    /// </summary>
    /// <param name="tenantId">The tenant identifier whose settings should be resolved.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The persisted or default <see cref="CrmTenantSettings"/> entity.</returns>
    public async Task<CrmTenantSettings> GetOrCreateTenantSettingsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var existing = await _context
            .TenantSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted, ct);

        if (existing != null)
        {
            return existing;
        }

        var defaultCurrency = "SAR";
        if (_tenantInfoResolver != null)
        {
            var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
            if (!string.IsNullOrWhiteSpace(tenantInfo?.CountryCode))
            {
                defaultCurrency = CountryCurrencyMap
                    .Resolve(tenantInfo.CountryCode.Trim())
                    .ToString();
            }
            else if (tenantInfo?.IsInternal == true)
            {
                defaultCurrency = InternalTenantConstants.ScripeCurrencyCode;
            }
        }

        return new CrmTenantSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BaseCurrencyCode = defaultCurrency,
            DefaultDealCurrencyCode = defaultCurrency,
            AutoConvertAmountsToBase = true,
            ShowDualCurrencyBadges = true,
            StageGateStrictness = "strict",
            RequireVerifiedPartyOnProposal = true,
            RequireCloseNotesOnWin = true,
            DefaultLeadSource = "Inbound",
            SlaLeadResponseHours = 4,
            StalledDealThresholdDays = 14,
        };
    }

    /// <summary>
    /// Retrieves the user's CRM preference overrides within the tenant, or returns a clean in-memory default if none exists yet.
    /// </summary>
    public async Task<CrmUserPreferenceSettings> GetOrCreateUserPreferencesAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    )
    {
        var existing = await _context
            .UserPreferences.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.TenantId == tenantId && p.UserId == userId && !p.IsDeleted,
                ct
            );

        if (existing != null)
        {
            return existing;
        }

        return new CrmUserPreferenceSettings
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            OverrideCurrencyCode = null,
            DefaultDealViewMode = "Kanban",
            AutoConvertAmountsOverride = null,
            ShowDualCurrencyBadgesOverride = null,
            DailyDigestEnabled = true,
            StageMoveNotificationsEnabled = true,
        };
    }

    /// <summary>
    /// Persists updates to the tenant's CRM settings (upserts if not yet persisted).
    /// </summary>
    public async Task UpdateTenantSettingsAsync(
        CrmTenantSettings settings,
        CancellationToken ct = default
    )
    {
        var tracked = await _context.TenantSettings.FirstOrDefaultAsync(
            s => (s.Id == settings.Id || s.TenantId == settings.TenantId) && !s.IsDeleted,
            ct
        );

        if (tracked != null)
        {
            ApplyTenantSettingsValues(tracked, settings);
            await _context.SaveChangesAsync(ct);
            return;
        }

        settings.AdvanceRowVersion();
        _context.TenantSettings.Add(settings);
        await _context.SaveChangesAsync(ct);
    }

    private static void ApplyTenantSettingsValues(
        CrmTenantSettings tracked,
        CrmTenantSettings settings
    )
    {
        tracked.BaseCurrencyCode = settings.BaseCurrencyCode;
        tracked.DefaultDealCurrencyCode = settings.DefaultDealCurrencyCode;
        tracked.AutoConvertAmountsToBase = settings.AutoConvertAmountsToBase;
        tracked.ShowDualCurrencyBadges = settings.ShowDualCurrencyBadges;
        tracked.AllowUserCurrencyOverride = settings.AllowUserCurrencyOverride;
        tracked.SnapshotExchangeRateOnDealCreation = settings.SnapshotExchangeRateOnDealCreation;
        tracked.StageGateStrictness = settings.StageGateStrictness;
        tracked.RequireVerifiedPartyOnProposal = settings.RequireVerifiedPartyOnProposal;
        tracked.RequireCloseNotesOnWin = settings.RequireCloseNotesOnWin;
        tracked.DefaultLeadSource = settings.DefaultLeadSource;
        tracked.SlaLeadResponseHours = settings.SlaLeadResponseHours;
        tracked.StalledDealThresholdDays = settings.StalledDealThresholdDays;
        tracked.DuplicateDetectionMode = settings.DuplicateDetectionMode;
        tracked.LeadAutoAssignmentRule = settings.LeadAutoAssignmentRule;
        tracked.EnableCatalogPricingQuoteHandoff = settings.EnableCatalogPricingQuoteHandoff;
        tracked.EnableVenueAcademyCommercialHandoff = settings.EnableVenueAcademyCommercialHandoff;
        tracked.AutoCreateWorkItemsOnStageMove = settings.AutoCreateWorkItemsOnStageMove;
        tracked.DefaultCommunicationChannel = settings.DefaultCommunicationChannel;
        tracked.AutoSyncPartyKernelOnConvert = settings.AutoSyncPartyKernelOnConvert;
        tracked.DefaultDealViewMode = settings.DefaultDealViewMode;
        tracked.DefaultPipelineCode = settings.DefaultPipelineCode;
        tracked.CardDensity = settings.CardDensity;
        tracked.LeadVisibilityDefault = settings.LeadVisibilityDefault;
        tracked.OpportunityVisibilityDefault = settings.OpportunityVisibilityDefault;
        tracked.AccountVisibilityDefault = settings.AccountVisibilityDefault;
        tracked.ContactVisibilityDefault = settings.ContactVisibilityDefault;
        tracked.ActivityVisibilityDefault = settings.ActivityVisibilityDefault;
        tracked.DefaultInboundTeamId = settings.DefaultInboundTeamId;
        tracked.CustomFieldsConfigJson = settings.CustomFieldsConfigJson;
        tracked.AdvanceRowVersion();
        settings.AdvanceRowVersion();
    }

    /// <summary>
    /// Persists updates to the user's CRM preference overrides (upserts if not yet persisted).
    /// </summary>
    public async Task UpdateUserPreferencesAsync(
        CrmUserPreferenceSettings preferences,
        CancellationToken ct = default
    )
    {
        var tracked = await _context.UserPreferences.FirstOrDefaultAsync(
            p =>
                (
                    p.Id == preferences.Id
                    || (p.TenantId == preferences.TenantId && p.UserId == preferences.UserId)
                ) && !p.IsDeleted,
            ct
        );

        if (tracked != null)
        {
            ApplyUserPreferencesValues(tracked, preferences);
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await _context.Entry(tracked).ReloadAsync(ct);
                ApplyUserPreferencesValues(tracked, preferences);
                await _context.SaveChangesAsync(ct);
            }
            return;
        }

        preferences.AdvanceRowVersion();
        _context.UserPreferences.Add(preferences);
        await _context.SaveChangesAsync(ct);
    }

    private static void ApplyUserPreferencesValues(
        CrmUserPreferenceSettings tracked,
        CrmUserPreferenceSettings preferences
    )
    {
        tracked.OverrideCurrencyCode = preferences.OverrideCurrencyCode;
        tracked.DefaultDealViewMode = preferences.DefaultDealViewMode;
        tracked.DefaultPipelineCode = preferences.DefaultPipelineCode;
        tracked.CardDensity = preferences.CardDensity;
        tracked.AutoConvertAmountsOverride = preferences.AutoConvertAmountsOverride;
        tracked.ShowDualCurrencyBadgesOverride = preferences.ShowDualCurrencyBadgesOverride;
        tracked.DailyDigestEnabled = preferences.DailyDigestEnabled;
        tracked.StageMoveNotificationsEnabled = preferences.StageMoveNotificationsEnabled;
        tracked.AdvanceRowVersion();
        preferences.AdvanceRowVersion();
    }
}

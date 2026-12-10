using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Domain.Enums;
using CRM.Application.DTOs.Settings;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Handler for GetCrmSettingsQuery. Resolves tenant CRM settings, per-user preference overrides,
/// and live multi-currency exchange rates from ICurrencyExchangeService.
/// </summary>
public sealed class GetCrmSettingsQueryHandler
    : IRequestHandler<GetCrmSettingsQuery, Result<CrmSettingsResponseDto>>
{
    private static readonly Dictionary<string, decimal> DefaultUsdRates = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["USD"] = 1.0m,
        ["SAR"] = 3.75m,
        ["EGP"] = 49.50m,
        ["AED"] = 3.6725m,
        ["EUR"] = 0.92m,
        ["GBP"] = 0.79m,
        ["KWD"] = 0.308m,
        ["QAR"] = 3.64m,
        ["BHD"] = 0.376m,
        ["OMR"] = 0.385m,
    };

    private readonly ICrmSettingsRepository _settingsRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyExchangeService? _currencyExchangeService;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly IIdEncryptionService? _idEncryption;

    /// <summary>
    /// Initializes a new instance of GetCrmSettingsQueryHandler.
    /// </summary>
    public GetCrmSettingsQueryHandler(
        ICrmSettingsRepository settingsRepository,
        ICurrentUser currentUser,
        ICurrencyExchangeService? currencyExchangeService = null,
        ICommercialCapabilityResolver? capabilityResolver = null,
        IIdEncryptionService? idEncryption = null
    )
    {
        _settingsRepository = settingsRepository;
        _currentUser = currentUser;
        _currencyExchangeService = currencyExchangeService;
        _capabilityResolver = capabilityResolver;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Handles GetCrmSettingsQuery and builds the unified CrmSettingsResponseDto.
    /// </summary>
    public async Task<Result<CrmSettingsResponseDto>> Handle(
        GetCrmSettingsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.overview.read")
            && !_currentUser.HasPermission("crm.settings.manage")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.overview.read."
            );
        }

        var userId = _currentUser.Id ?? Guid.Empty;

        var tenantSettings = await _settingsRepository.GetOrCreateTenantSettingsAsync(
            tenantId.Value,
            ct
        );
        var userPrefs = await _settingsRepository.GetOrCreateUserPreferencesAsync(
            tenantId.Value,
            userId,
            ct
        );

        return await BuildResponseAsync(
            tenantSettings,
            userPrefs,
            _currencyExchangeService,
            _capabilityResolver,
            tenantId.Value,
            ct,
            _idEncryption
        );
    }

    /// <summary>
    /// Maps persisted tenant settings, user preferences, and live exchange rates into CrmSettingsResponseDto.
    /// Enforces Dual-Tier Inheritance: if AllowUserCurrencyOverride is false, EffectiveBaseCurrencyCode locks to TenantSettings.BaseCurrencyCode.
    /// </summary>
    public static async Task<CrmSettingsResponseDto> BuildResponseAsync(
        CrmTenantSettings tenantSettings,
        CrmUserPreferenceSettings userPrefs,
        ICurrencyExchangeService? currencyExchangeService,
        ICommercialCapabilityResolver? capabilityResolver = null,
        Guid? tenantId = null,
        CancellationToken ct = default,
        IIdEncryptionService? idEncryption = null
    )
    {
        var rates = new Dictionary<string, decimal>(
            DefaultUsdRates,
            StringComparer.OrdinalIgnoreCase
        );
        DateTime? lastUpdated = DateTime.UtcNow;

        if (currencyExchangeService is not null)
        {
            try
            {
                var liveRates = await currencyExchangeService.GetAllRatesAsync(Currency.USD);
                foreach (var (currency, rate) in liveRates)
                {
                    if (rate > 0)
                    {
                        rates[currency.ToString().ToUpperInvariant()] = rate;
                    }
                }

                lastUpdated = await currencyExchangeService.GetLastUpdateTimeAsync()
                    ?? DateTime.UtcNow;
            }
            catch
            {
                // Safe fallback to DefaultUsdRates if live rate service is unreachable
            }
        }

        var effectiveCurrency =
            tenantSettings.AllowUserCurrencyOverride
            && !string.IsNullOrWhiteSpace(userPrefs.OverrideCurrencyCode)
                ? userPrefs.OverrideCurrencyCode.Trim().ToUpperInvariant()
                : tenantSettings.BaseCurrencyCode.Trim().ToUpperInvariant();

        var effectiveAutoConvert = userPrefs.AutoConvertAmountsOverride
            ?? tenantSettings.AutoConvertAmountsToBase;
        var effectiveDualBadges = userPrefs.ShowDualCurrencyBadgesOverride
            ?? tenantSettings.ShowDualCurrencyBadges;

        var tenantDto = new CrmTenantSettingsDto(
            TenantId: tenantSettings.TenantId ?? Guid.Empty,
            BaseCurrencyCode: tenantSettings.BaseCurrencyCode,
            DefaultDealCurrencyCode: tenantSettings.DefaultDealCurrencyCode,
            AutoConvertAmountsToBase: tenantSettings.AutoConvertAmountsToBase,
            ShowDualCurrencyBadges: tenantSettings.ShowDualCurrencyBadges,
            AllowUserCurrencyOverride: tenantSettings.AllowUserCurrencyOverride,
            SnapshotExchangeRateOnDealCreation: tenantSettings.SnapshotExchangeRateOnDealCreation,
            StageGateStrictness: tenantSettings.StageGateStrictness,
            RequireVerifiedPartyOnProposal: tenantSettings.RequireVerifiedPartyOnProposal,
            RequireCloseNotesOnWin: tenantSettings.RequireCloseNotesOnWin,
            DefaultLeadSource: tenantSettings.DefaultLeadSource,
            SlaLeadResponseHours: tenantSettings.SlaLeadResponseHours,
            StalledDealThresholdDays: tenantSettings.StalledDealThresholdDays,
            DuplicateDetectionMode: tenantSettings.DuplicateDetectionMode,
            LeadAutoAssignmentRule: tenantSettings.LeadAutoAssignmentRule,
            EnableCatalogPricingQuoteHandoff: tenantSettings.EnableCatalogPricingQuoteHandoff,
            EnableVenueAcademyCommercialHandoff: tenantSettings.EnableVenueAcademyCommercialHandoff,
            AutoCreateWorkItemsOnStageMove: tenantSettings.AutoCreateWorkItemsOnStageMove,
            DefaultCommunicationChannel: tenantSettings.DefaultCommunicationChannel,
            AutoSyncPartyKernelOnConvert: tenantSettings.AutoSyncPartyKernelOnConvert,
            CustomFieldsConfigJson: tenantSettings.CustomFieldsConfigJson,
            RowVersion: Convert.ToBase64String(
                tenantSettings.RowVersion ?? Guid.NewGuid().ToByteArray()
            ),
            DefaultDealViewMode: tenantSettings.DefaultDealViewMode,
            DefaultPipelineCode: tenantSettings.DefaultPipelineCode,
            CardDensity: tenantSettings.CardDensity,
            LeadVisibilityDefault: tenantSettings.LeadVisibilityDefault,
            OpportunityVisibilityDefault: tenantSettings.OpportunityVisibilityDefault,
            AccountVisibilityDefault: tenantSettings.AccountVisibilityDefault,
            ContactVisibilityDefault: tenantSettings.ContactVisibilityDefault,
            ActivityVisibilityDefault: tenantSettings.ActivityVisibilityDefault,
            DefaultInboundTeamId: tenantSettings.DefaultInboundTeamId.HasValue
                ? (
                    idEncryption is not null
                        ? idEncryption.Encrypt(tenantSettings.DefaultInboundTeamId.Value)
                        : tenantSettings.DefaultInboundTeamId.Value.ToString()
                )
                : null
        );

        var userDto = new CrmUserPreferencesDto(
            UserId: userPrefs.UserId,
            OverrideCurrencyCode: userPrefs.OverrideCurrencyCode,
            DefaultDealViewMode: userPrefs.DefaultDealViewMode,
            DefaultPipelineCode: userPrefs.DefaultPipelineCode,
            CardDensity: userPrefs.CardDensity,
            AutoConvertAmountsOverride: userPrefs.AutoConvertAmountsOverride,
            ShowDualCurrencyBadgesOverride: userPrefs.ShowDualCurrencyBadgesOverride,
            DailyDigestEnabled: userPrefs.DailyDigestEnabled,
            StageMoveNotificationsEnabled: userPrefs.StageMoveNotificationsEnabled,
            RowVersion: Convert.ToBase64String(userPrefs.RowVersion ?? Guid.NewGuid().ToByteArray())
        );

        var effectiveViewMode = !string.IsNullOrWhiteSpace(userPrefs.DefaultDealViewMode)
            ? userPrefs.DefaultDealViewMode
            : tenantSettings.DefaultDealViewMode;
        var effectivePipelineCode = !string.IsNullOrWhiteSpace(userPrefs.DefaultPipelineCode)
            ? userPrefs.DefaultPipelineCode
            : tenantSettings.DefaultPipelineCode;
        var effectiveCardDensity = !string.IsNullOrWhiteSpace(userPrefs.CardDensity)
            ? userPrefs.CardDensity
            : tenantSettings.CardDensity;

        var resolvedTenantId = tenantId ?? tenantSettings.TenantId ?? Guid.Empty;
        var isSportsCoreAvailable = false;
        if (capabilityResolver is not null && resolvedTenantId != Guid.Empty)
        {
            var capabilities = await capabilityResolver.ResolveAsync(resolvedTenantId, ct);
            isSportsCoreAvailable = capabilities.CanUseSportsCore;
        }

        return new CrmSettingsResponseDto(
            EffectiveBaseCurrencyCode: effectiveCurrency,
            EffectiveAutoConvertToBase: effectiveAutoConvert,
            EffectiveShowDualCurrencyBadges: effectiveDualBadges,
            TenantSettings: tenantDto,
            UserPreferences: userDto,
            ExchangeRatesUsdBase: rates,
            LastRateUpdatedAtUtc: lastUpdated,
            EffectiveDealViewMode: effectiveViewMode,
            EffectivePipelineCode: effectivePipelineCode,
            EffectiveCardDensity: effectiveCardDensity,
            IsSportsCoreAvailable: isSportsCoreAvailable
        );
    }
}

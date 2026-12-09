namespace CRM.Application.DTOs.Settings;

/// <summary>
/// Combined CRM settings response DTO uniting tenant configuration, user overrides, and live exchange rates.
/// </summary>
public sealed record CrmSettingsResponseDto(
    string EffectiveBaseCurrencyCode,
    bool EffectiveAutoConvertToBase,
    bool EffectiveShowDualCurrencyBadges,
    CrmTenantSettingsDto TenantSettings,
    CrmUserPreferencesDto UserPreferences,
    IReadOnlyDictionary<string, decimal> ExchangeRatesUsdBase,
    DateTime? LastRateUpdatedAtUtc,
    string EffectiveDealViewMode = "Kanban",
    string EffectivePipelineCode = "default",
    string EffectiveCardDensity = "Comfortable",
    bool IsSportsCoreAvailable = false
);

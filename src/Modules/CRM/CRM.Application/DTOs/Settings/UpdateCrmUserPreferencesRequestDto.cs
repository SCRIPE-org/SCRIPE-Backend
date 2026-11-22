namespace CRM.Application.DTOs.Settings;

/// <summary>
/// Request payload for updating per-user CRM workspace preference overrides.
/// </summary>
public sealed record UpdateCrmUserPreferencesRequestDto(
    string? OverrideCurrencyCode,
    string DefaultDealViewMode,
    string DefaultPipelineCode = "default",
    string CardDensity = "Comfortable",
    bool? AutoConvertAmountsOverride = null,
    bool? ShowDualCurrencyBadgesOverride = null,
    bool DailyDigestEnabled = true,
    bool StageMoveNotificationsEnabled = true,
    string? ExpectedRowVersion = null
);

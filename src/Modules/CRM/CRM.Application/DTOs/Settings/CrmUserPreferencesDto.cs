namespace CRM.Application.DTOs.Settings;

/// <summary>
/// Per-user CRM workspace preference overrides DTO.
/// </summary>
public sealed record CrmUserPreferencesDto(
    Guid UserId,
    string? OverrideCurrencyCode,
    string DefaultDealViewMode,
    string DefaultPipelineCode,
    string CardDensity,
    bool? AutoConvertAmountsOverride,
    bool? ShowDualCurrencyBadgesOverride,
    bool DailyDigestEnabled,
    bool StageMoveNotificationsEnabled,
    string RowVersion
);

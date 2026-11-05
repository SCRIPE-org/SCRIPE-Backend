namespace CRM.Application.DTOs.Settings;

/// <summary>
/// Tenant-wide CRM configuration DTO across all 4 governance domains.
/// </summary>
public sealed record CrmTenantSettingsDto(
    Guid TenantId,
    string BaseCurrencyCode,
    string DefaultDealCurrencyCode,
    bool AutoConvertAmountsToBase,
    bool ShowDualCurrencyBadges,
    bool AllowUserCurrencyOverride,
    bool SnapshotExchangeRateOnDealCreation,
    string StageGateStrictness,
    bool RequireVerifiedPartyOnProposal,
    bool RequireCloseNotesOnWin,
    string DefaultLeadSource,
    int SlaLeadResponseHours,
    int StalledDealThresholdDays,
    string DuplicateDetectionMode,
    string LeadAutoAssignmentRule,
    bool EnableCatalogPricingQuoteHandoff,
    bool EnableVenueAcademyCommercialHandoff,
    bool AutoCreateWorkItemsOnStageMove,
    string DefaultCommunicationChannel,
    bool AutoSyncPartyKernelOnConvert,
    string? CustomFieldsConfigJson,
    string RowVersion,
    string DefaultDealViewMode = "Kanban",
    string DefaultPipelineCode = "default",
    string CardDensity = "Comfortable"
);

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
    string EffectiveCardDensity = "Comfortable"
);

/// <summary>
/// Request payload for updating tenant-wide CRM configuration.
/// </summary>
public sealed record UpdateCrmTenantSettingsRequestDto(
    string BaseCurrencyCode,
    string DefaultDealCurrencyCode,
    bool AutoConvertAmountsToBase,
    bool ShowDualCurrencyBadges,
    string StageGateStrictness,
    bool RequireVerifiedPartyOnProposal,
    bool RequireCloseNotesOnWin,
    string DefaultLeadSource,
    int SlaLeadResponseHours,
    int StalledDealThresholdDays,
    bool AllowUserCurrencyOverride = true,
    bool SnapshotExchangeRateOnDealCreation = true,
    string DuplicateDetectionMode = "strict",
    string LeadAutoAssignmentRule = "round_robin",
    bool EnableCatalogPricingQuoteHandoff = true,
    bool EnableVenueAcademyCommercialHandoff = true,
    bool AutoCreateWorkItemsOnStageMove = true,
    string DefaultCommunicationChannel = "email",
    bool AutoSyncPartyKernelOnConvert = true,
    string? CustomFieldsConfigJson = null,
    string? ExpectedRowVersion = null,
    string DefaultDealViewMode = "Kanban",
    string DefaultPipelineCode = "default",
    string CardDensity = "Comfortable"
);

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

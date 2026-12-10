namespace CRM.Application.DTOs.Settings;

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
    string CardDensity = "Comfortable",
    string? ExchangeRatesJson = null,
    string? LeadVisibilityDefault = null,
    string? OpportunityVisibilityDefault = null,
    string? AccountVisibilityDefault = null,
    string? ContactVisibilityDefault = null,
    string? ActivityVisibilityDefault = null,
    string? DefaultInboundTeamId = null
);

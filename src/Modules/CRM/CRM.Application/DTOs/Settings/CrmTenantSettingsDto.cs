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
    string CardDensity = "Comfortable",
    string LeadVisibilityDefault = "own",
    string OpportunityVisibilityDefault = "own",
    string AccountVisibilityDefault = "team",
    string ContactVisibilityDefault = "team",
    string ActivityVisibilityDefault = "team",
    string? DefaultInboundTeamId = null
);

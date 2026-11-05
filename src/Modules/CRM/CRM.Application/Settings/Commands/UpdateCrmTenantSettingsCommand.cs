using AstraFlow.Mediator;
using Core.Application.Common;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Settings.Commands;

/// <summary>
/// Command to update tenant-wide CRM module configuration across all 4 governance domains.
/// </summary>
public sealed record UpdateCrmTenantSettingsCommand(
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
) : IRequest<Result<CrmSettingsResponseDto>>;

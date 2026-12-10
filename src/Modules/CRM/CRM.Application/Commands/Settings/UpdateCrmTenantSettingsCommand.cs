using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Commands.Settings;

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
    string CardDensity = "Comfortable",
    string? ExchangeRatesJson = null,
    string? LeadVisibilityDefault = null,
    string? OpportunityVisibilityDefault = null,
    string? AccountVisibilityDefault = null,
    string? ContactVisibilityDefault = null,
    string? ActivityVisibilityDefault = null,
    string? DefaultInboundTeamId = null,
    string? IdempotencyKey = null
) : ICommand<CrmSettingsResponseDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}

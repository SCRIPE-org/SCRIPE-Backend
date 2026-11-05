using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Tenant-scoped CRM module configuration aggregate across 4 governance domains:
/// 1. Multi-Currency &amp; Triple-Value FX Engine
/// 2. Lead &amp; Deal Governance Policies
/// 3. Cross-Module SCRIPE Sports OS Integrations Hub
/// 4. Custom Fields &amp; Workflow Studio Bindings
/// </summary>
public class CrmTenantSettings : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    // --- Domain 1: Multi-Currency & Triple-Value FX Engine ---

    /// <summary>
    /// ISO 4217 base reporting currency code for the tenant's CRM workspace (e.g. "SAR", "EGP", "USD", "EUR", "AED", "GBP").
    /// </summary>
    public string BaseCurrencyCode { get; set; } = "SAR";

    /// <summary>
    /// Default ISO 4217 currency code pre-selected when creating new deals or leads.
    /// </summary>
    public string DefaultDealCurrencyCode { get; set; } = "SAR";

    /// <summary>
    /// Whether foreign-currency deals and leads are automatically converted into the base reporting currency using live exchange rates.
    /// </summary>
    public bool AutoConvertAmountsToBase { get; set; } = true;

    /// <summary>
    /// Whether cards, tables, and reports display both the original deal currency and the converted base currency badge.
    /// </summary>
    public bool ShowDualCurrencyBadges { get; set; } = true;

    /// <summary>
    /// Whether individual users are permitted to override their personal display currency or are locked to the tenant BaseCurrencyCode.
    /// </summary>
    public bool AllowUserCurrencyOverride { get; set; } = true;

    /// <summary>
    /// Triple-Value FX Accounting: Whether deal creation snapshots the historical FX rate alongside native amount and live effective display currency.
    /// </summary>
    public bool SnapshotExchangeRateOnDealCreation { get; set; } = true;

    // --- Domain 2: Lead & Deal Governance Policies ---

    /// <summary>
    /// Stage gate enforcement strictness ("strict" blocks transition until required fields are filled; "advisory" allows manager override).
    /// </summary>
    public string StageGateStrictness { get; set; } = "strict";

    /// <summary>
    /// Whether advancing to Proposal or Negotiation requires a verified PartyKernel Organization/Person link.
    /// </summary>
    public bool RequireVerifiedPartyOnProposal { get; set; } = true;

    /// <summary>
    /// Whether closing an opportunity as Won requires commercial close notes.
    /// </summary>
    public bool RequireCloseNotesOnWin { get; set; } = true;

    /// <summary>
    /// Default lead intake source channel (e.g. "Inbound", "Website", "Referral", "DirectOutreach", "Event").
    /// </summary>
    public string DefaultLeadSource { get; set; } = "Inbound";

    /// <summary>
    /// Target lead first-response SLA in hours.
    /// </summary>
    public int SlaLeadResponseHours { get; set; } = 4;

    /// <summary>
    /// Inactivity threshold in days before an open opportunity is flagged as stalled.
    /// </summary>
    public int StalledDealThresholdDays { get; set; } = 14;

    /// <summary>
    /// Duplicate detection strictness ("strict" blocks exact email/phone/taxId duplicates; "fuzzy" warns on similar names; "advisory" logs only).
    /// </summary>
    public string DuplicateDetectionMode { get; set; } = "strict";

    /// <summary>
    /// Automated lead assignment rule ("round_robin", "territory", or "manual").
    /// </summary>
    public string LeadAutoAssignmentRule { get; set; } = "round_robin";

    // --- Domain 3: Cross-Module SCRIPE Sports OS Integrations Hub ---

    /// <summary>
    /// Whether opportunities link to CatalogPricing price lists and emit DealWon invoice handoff events to Finance.
    /// </summary>
    public bool EnableCatalogPricingQuoteHandoff { get; set; } = true;

    /// <summary>
    /// Whether B2B Corporate Venue Block-Booking and Academy Group Sponsorship handoffs are enabled on DealWon.
    /// </summary>
    public bool EnableVenueAcademyCommercialHandoff { get; set; } = true;

    /// <summary>
    /// Whether stage transitions and SLA breaches automatically create follow-up tasks in WorkManagement.
    /// </summary>
    public bool AutoCreateWorkItemsOnStageMove { get; set; } = true;

    /// <summary>
    /// Default omnichannel communication channel ("email", "whatsapp", or "in_app").
    /// </summary>
    public string DefaultCommunicationChannel { get; set; } = "email";

    /// <summary>
    /// Whether converting a qualified lead automatically provisions/syncs Organization &amp; Person records in PartyKernel.
    /// </summary>
    public bool AutoSyncPartyKernelOnConvert { get; set; } = true;

    /// <summary>
    /// Serialized JSON array of CRM custom field definitions bound to CRM entities and workflow stage exit gates.
    /// </summary>
    public string? CustomFieldsConfigJson { get; set; }

    // --- Domain 4: Workspace Defaults & Personalization ---

    /// <summary>
    /// Default tenant-level opportunity board view mode ("Kanban", "Table", or "SplitPane").
    /// </summary>
    public string DefaultDealViewMode { get; set; } = "Kanban";

    /// <summary>
    /// Default commercial pipeline code pre-selected when opening the workspace.
    /// </summary>
    public string DefaultPipelineCode { get; set; } = "default";

    /// <summary>
    /// Default tenant-level UI card density ("Comfortable" or "Compact").
    /// </summary>
    public string CardDensity { get; set; } = "Comfortable";

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}

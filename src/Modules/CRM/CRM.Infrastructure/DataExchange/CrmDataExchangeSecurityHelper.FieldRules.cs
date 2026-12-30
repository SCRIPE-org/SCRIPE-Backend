namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Canonical FLS alias pairs and Write-FLS column rules for <see cref="CrmDataExchangeSecurityHelper"/>.
/// </summary>
internal static partial class CrmDataExchangeSecurityHelper
{
    internal static readonly (string ColumnKey, string Alias)[] LeadAliases =
    [
        .. CrmExportVisibilityHelper.LeadAliases,
        ("Email", "SubmissionEmail"),
        ("Phone", "SubmissionPhone"),
        ("EstimatedValue", "Amount"),
        ("Currency", "CurrencyCode"),
        ("Notes", "Comments"),
        ("QualificationNotes", "leadBantNotes"),
        ("Source", "leadSourceChannel"),
        ("DisqualificationReasonCode", "lossReason"),
        ("DisqualificationReason", "lossReason"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] OpportunityAliases =
    [
        .. CrmExportVisibilityHelper.OpportunityAliases,
        ("Title", "Name"),
        ("EstimatedAmount", "Amount"),
        ("StageKey", "Stage"),
        ("StageLabelEnSnapshot", "StageKey"),
        ("DealKind", "Type"),
        ("CompetitorName", "Competitor"),
        ("LossReasonCode", "LossReason"),
        ("Rationale", "Notes"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] AccountAliases =
    [
        .. CrmExportVisibilityHelper.AccountAliases,
        ("OrganizationNameEn", "ContactLegalNameEn"),
        ("OrganizationNameAr", "ContactLegalNameAr"),
        ("CommercialTierCode", "TierCode"),
        ("CommercialTierCode", "Tier"),
        ("PreferredCurrencyCode", "CurrencyCode"),
        ("PreferredCurrencyCode", "Currency"),
        ("CommercialNotes", "Notes"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] ContactAliases =
    [
        .. CrmExportVisibilityHelper.ContactAliases,
        ("FullNameEn", "PersonLegalNameEn"),
        ("FullNameAr", "PersonLegalNameAr"),
        ("DepartmentName", "Department"),
        ("CommercialNotes", "Notes"),
    ];

    internal static readonly (
        string ColumnKey,
        bool PreservesBlankOnUpdate,
        bool IsLookup
    )[] LeadWriteFieldRules =
    [
        ("Title", true, false),
        ("FirstName", false, false),
        ("LastName", false, false),
        ("CompanyName", false, false),
        ("Email", true, false),
        ("Phone", false, false),
        ("Source", true, false),
        ("EstimatedValue", false, false),
        ("Currency", true, false),
        ("Status", true, false),
        ("Notes", false, false),
        ("QualificationDecision", true, false),
        ("QualificationNotes", false, false),
        ("DisqualificationReasonCode", false, false),
        ("DisqualificationReason", false, false),
    ];

    internal static readonly (
        string ColumnKey,
        bool PreservesBlankOnUpdate,
        bool IsLookup
    )[] OpportunityWriteFieldRules =
    [
        ("Title", true, false),
        ("Account", true, true),
        ("Lead", true, true),
        ("StageKey", true, false),
        ("DealKind", true, false),
        ("EstimatedAmount", true, false),
        ("CurrencyCode", true, false),
        ("ExpectedCloseDate", false, false),
        ("Rationale", false, false),
        ("CompetitorName", false, false),
        ("LossReasonCode", false, false),
        ("PrimaryContactRole", false, false),
        ("SolutionFitConfirmed", true, false),
        ("DirectCreateSource", false, false),
    ];

    internal static readonly (
        string ColumnKey,
        bool PreservesBlankOnUpdate,
        bool IsLookup
    )[] AccountWriteFieldRules =
    [
        ("OrganizationNameEn", true, false),
        ("OrganizationNameAr", true, false),
        ("CommercialTierCode", true, false),
        ("PreferredCurrencyCode", true, false),
        ("CommercialNotes", false, false),
        ("Email", true, false),
        ("Phone", true, false),
        ("IsActive", true, false),
    ];

    internal static readonly (
        string ColumnKey,
        bool PreservesBlankOnUpdate,
        bool IsLookup
    )[] ContactWriteFieldRules =
    [
        ("FullNameEn", true, false),
        ("FullNameAr", true, false),
        ("PrimaryAccount", true, true),
        ("JobTitleSnapshot", false, false),
        ("DepartmentName", false, false),
        ("CommercialNotes", false, false),
        ("Email", true, false),
        ("Phone", true, false),
        ("IsActive", true, false),
    ];

    internal static readonly (
        string ColumnKey,
        bool PreservesBlankOnUpdate,
        bool IsLookup
    )[] ActivityWriteFieldRules =
    [
        ("ActivityKind", true, false),
        ("Summary", true, false),
        ("BodyText", false, false),
        ("OccurredAtUtc", false, false),
        ("ContainsPii", false, false),
        ("Account", true, true),
        ("Lead", true, true),
        ("Opportunity", true, true),
    ];
}

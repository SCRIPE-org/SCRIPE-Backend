namespace CRM.Application.Common;

/// <summary>
/// Resolved human-readable display metadata for a CRM Lead or Opportunity record.
/// </summary>
public sealed record CrmRecordDisplayNames(
    string? CanonicalContactDisplayName,
    string? AccountDisplayName,
    string? PrimaryContactName,
    string? OwnerDisplayName
);

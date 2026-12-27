using CRM.Domain.Entities;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Pre-validated Account import row snapshot passed between validation and chunk persistence.
/// </summary>
internal sealed record PreValidatedAccountRow(
    string? OrgNameEn,
    string? OrgNameAr,
    string? CanonicalTier,
    string? PreferredCurrency,
    bool? ParsedIsActive,
    CrmAccountContactRef? DirectMatch
);

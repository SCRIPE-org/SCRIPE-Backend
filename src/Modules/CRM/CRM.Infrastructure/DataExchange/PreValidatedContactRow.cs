using CRM.Domain.Entities;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Pre-validated Contact import row snapshot passed between validation and chunk persistence.
/// </summary>
internal sealed record PreValidatedContactRow(
    string? FullNameEn,
    string? FullNameAr,
    Guid? PrimaryAccountId,
    bool? ParsedIsActive,
    CrmPersonContactRef? DirectMatch
);

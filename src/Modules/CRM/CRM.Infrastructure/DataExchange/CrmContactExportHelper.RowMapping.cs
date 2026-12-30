using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Fallback in-memory search matching and column mapping helpers for <see cref="CrmContactExportHelper"/>.
/// </summary>
internal static partial class CrmContactExportHelper
{
    private static bool MatchesInMemoryFallbackSearch(
        CrmPersonContactRef contact,
        CrmContactMaskedSummaryDto? summary,
        string? email,
        string? phone,
        string? accountName,
        string needle,
        bool canSearchNameEn,
        bool canSearchNameAr,
        bool canSearchEmail,
        bool canSearchPhone,
        bool canSearchAccount,
        bool canSearchJobTitle,
        bool canSearchDept,
        bool canSearchNotes
    ) =>
        (
            canSearchNameEn
            && (summary?.LegalNameEn?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
        )
        || (
            canSearchNameAr
            && (summary?.LegalNameAr?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
        )
        || (
            canSearchEmail && (email?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
        )
        || (
            canSearchPhone && (phone?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
        )
        || (
            canSearchAccount
            && (accountName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
        )
        || (
            canSearchJobTitle
            && (
                contact.JobTitleSnapshot?.Contains(needle, StringComparison.OrdinalIgnoreCase)
                ?? false
            )
        )
        || (
            canSearchDept
            && (
                contact.DepartmentName?.Contains(needle, StringComparison.OrdinalIgnoreCase)
                ?? false
            )
        )
        || (
            canSearchNotes
            && (
                contact.CommercialNotes?.Contains(needle, StringComparison.OrdinalIgnoreCase)
                ?? false
            )
        );

    private static Dictionary<string, string?> BuildExportRow(
        CrmPersonContactRef x,
        CrmContactMaskedSummaryDto? summary,
        string? email,
        string? phone,
        string? accountName,
        IReadOnlySet<string>? selected,
        IReadOnlySet<string> restrictedFields
    )
    {
        var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        CrmDataExchangeHelpers.TryAddColumn(row, selected, restrictedFields, "Id", x.Id.ToString());
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "FullNameEn",
            summary?.LegalNameEn
        );
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "FullNameAr",
            summary?.LegalNameAr
        );
        CrmDataExchangeHelpers.TryAddColumn(row, selected, restrictedFields, "Email", email);
        CrmDataExchangeHelpers.TryAddColumn(row, selected, restrictedFields, "Phone", phone);
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "PrimaryAccount",
            accountName
        );
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "JobTitleSnapshot",
            x.JobTitleSnapshot
        );
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "DepartmentName",
            x.DepartmentName
        );
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "CommercialNotes",
            x.CommercialNotes
        );
        CrmDataExchangeHelpers.TryAddColumn(
            row,
            selected,
            restrictedFields,
            "IsActive",
            x.IsActive ? "true" : "false"
        );
        CrmDataExchangeHelpers.AddAuditTimestampColumns(
            row,
            selected,
            restrictedFields,
            x.CreatedAt,
            x.ModifiedAt
        );
        return row;
    }
}

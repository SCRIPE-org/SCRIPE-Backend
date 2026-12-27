using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// FieldMask PATCH update helper for <see cref="CrmContactImportChunkExecutor"/>.
/// </summary>
internal static partial class CrmContactImportChunkExecutor
{
    private static void ApplyFieldMaskUpdate(
        CrmPersonContactRef existing,
        PreValidatedContactRow valid,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        List<BatchContactUpdateRequestItem> contactUpdates,
        List<BatchContactPointRequestItem> contactUpserts
    )
    {
        if (
            CrmDataExchangeHelpers.HasMappedField(context, "PrimaryAccount")
            && valid.PrimaryAccountId.HasValue
        )
            existing.PrimaryAccountId = valid.PrimaryAccountId;
        if (CrmDataExchangeHelpers.HasMappedField(context, "JobTitleSnapshot"))
            existing.JobTitleSnapshot = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "JobTitleSnapshot"
            );
        if (CrmDataExchangeHelpers.HasMappedField(context, "DepartmentName"))
            existing.DepartmentName = CrmDataExchangeHelpers.GetValue(row.Values, "DepartmentName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "CommercialNotes"))
            existing.CommercialNotes = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "CommercialNotes"
            );
        if (
            CrmDataExchangeHelpers.HasMappedField(context, "IsActive")
            && valid.ParsedIsActive.HasValue
        )
            existing.IsActive = valid.ParsedIsActive.Value;

        if (
            (
                CrmDataExchangeHelpers.HasMappedField(context, "FullNameEn")
                && !string.IsNullOrWhiteSpace(valid.FullNameEn)
            )
            || (
                CrmDataExchangeHelpers.HasMappedField(context, "FullNameAr")
                && valid.FullNameAr is not null
            )
        )
        {
            contactUpdates.Add(
                new BatchContactUpdateRequestItem(
                    existing.PersonContactId,
                    "Person",
                    valid.FullNameEn,
                    valid.FullNameAr
                )
            );
        }

        CrmDataExchangeHelpers.CollectContactPointUpdates(
            contactUpserts,
            existing.PersonContactId,
            context,
            row.Values
        );
        existing.ModifiedAt = DateTime.UtcNow;
        existing.ModifiedBy = context.ActorUserId;
    }
}

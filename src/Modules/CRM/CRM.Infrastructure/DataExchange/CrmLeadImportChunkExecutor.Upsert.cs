using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Lead entity instantiation and FieldMask PATCH update helpers for <see cref="CrmLeadImportChunkExecutor"/>.
/// </summary>
internal static partial class CrmLeadImportChunkExecutor
{
    private static CrmLead CreateLeadFromRow(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? title,
        string? email,
        string? phone,
        string? currency,
        decimal? parsedEstimatedValue,
        LeadStatus? parsedStatus,
        QualificationDecision? parsedDecision,
        DateTime utcNow
    )
    {
        var effectiveStatus =
            parsedStatus
            ?? (
                parsedDecision == QualificationDecision.Qualified ? LeadStatus.Qualified
                : parsedDecision == QualificationDecision.Disqualified ? LeadStatus.Disqualified
                : LeadStatus.New
            );
        var effectiveDecision =
            parsedDecision
            ?? (
                effectiveStatus == LeadStatus.Qualified ? QualificationDecision.Qualified
                : effectiveStatus == LeadStatus.Disqualified ? QualificationDecision.Disqualified
                : (QualificationDecision?)null
            );

        return new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = context.TenantId,
            OwnerUserId = context.ActorUserId,
            Title = title ?? "Imported Lead",
            FirstName = CrmDataExchangeHelpers.GetValue(row.Values, "FirstName"),
            LastName = CrmDataExchangeHelpers.GetValue(row.Values, "LastName"),
            CompanyName = CrmDataExchangeHelpers.GetValue(row.Values, "CompanyName"),
            Email = email,
            Phone = phone,
            Source = CrmDataExchangeHelpers.GetValue(row.Values, "Source") ?? "DataExchange",
            EstimatedValue = parsedEstimatedValue,
            Currency = currency ?? "SAR",
            Status = effectiveStatus,
            QualificationDecision = effectiveDecision,
            QualificationNotes = CrmDataExchangeHelpers.GetValue(row.Values, "QualificationNotes"),
            DisqualificationReasonCode = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "DisqualificationReasonCode"
            ),
            DisqualificationReason = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "DisqualificationReason"
            ),
            QualifiedAtUtc = effectiveStatus == LeadStatus.Qualified ? utcNow : null,
            QualifiedByUserId =
                effectiveStatus == LeadStatus.Qualified ? context.ActorUserId : null,
            DisqualifiedAtUtc = effectiveStatus == LeadStatus.Disqualified ? utcNow : null,
            Notes = CrmDataExchangeHelpers.GetValue(row.Values, "Notes"),
            SubmissionCompanyName = CrmDataExchangeHelpers.GetValue(row.Values, "CompanyName"),
            SubmissionEmail = email,
            SubmissionPhone = phone,
            SourceCode = CrmDataExchangeHelpers.GetValue(row.Values, "Source") ?? "DataExchange",
            CreatedBy = context.ActorUserId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
    }

    private static void ApplyFieldMaskUpdate(
        CrmLead existing,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? title,
        string? email,
        string? phone,
        string? currency,
        decimal? parsedEstimatedValue,
        LeadStatus? parsedStatus,
        QualificationDecision? parsedDecision,
        DateTime utcNow
    )
    {
        if (CrmDataExchangeHelpers.HasMappedField(context, "Title") && title is not null)
            existing.Title = title;
        if (CrmDataExchangeHelpers.HasMappedField(context, "FirstName"))
            existing.FirstName = CrmDataExchangeHelpers.GetValue(row.Values, "FirstName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "LastName"))
            existing.LastName = CrmDataExchangeHelpers.GetValue(row.Values, "LastName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "CompanyName"))
            existing.CompanyName = CrmDataExchangeHelpers.GetValue(row.Values, "CompanyName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "Email") && email is not null)
            existing.Email = email;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Phone"))
            existing.Phone = phone;
        if (
            CrmDataExchangeHelpers.HasMappedField(context, "Source")
            && CrmDataExchangeHelpers.GetValue(row.Values, "Source") is { } sourceVal
        )
        {
            existing.Source = sourceVal;
            existing.SourceCode = sourceVal;
        }
        if (CrmDataExchangeHelpers.HasMappedField(context, "EstimatedValue"))
            existing.EstimatedValue = parsedEstimatedValue;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Currency"))
            existing.Currency = currency ?? existing.Currency;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Notes"))
            existing.Notes = CrmDataExchangeHelpers.GetValue(row.Values, "Notes");
        if (CrmDataExchangeHelpers.HasMappedField(context, "QualificationNotes"))
            existing.QualificationNotes = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "QualificationNotes"
            );
        if (CrmDataExchangeHelpers.HasMappedField(context, "DisqualificationReasonCode"))
            existing.DisqualificationReasonCode = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "DisqualificationReasonCode"
            );
        if (CrmDataExchangeHelpers.HasMappedField(context, "DisqualificationReason"))
            existing.DisqualificationReason = CrmDataExchangeHelpers.GetValue(
                row.Values,
                "DisqualificationReason"
            );

        if (
            CrmDataExchangeHelpers.HasMappedField(context, "QualificationDecision")
            && parsedDecision.HasValue
        )
        {
            existing.QualificationDecision = parsedDecision;
            if (parsedDecision == QualificationDecision.Qualified)
            {
                existing.Status = LeadStatus.Qualified;
                existing.QualifiedAtUtc ??= utcNow;
                existing.QualifiedByUserId ??= context.ActorUserId;
                existing.DisqualifiedAtUtc = null;
                existing.DisqualificationReasonCode = null;
                existing.DisqualificationReason = null;
            }
            else if (parsedDecision == QualificationDecision.Disqualified)
            {
                existing.Status = LeadStatus.Disqualified;
                existing.DisqualifiedAtUtc ??= utcNow;
                existing.QualifiedAtUtc = null;
                existing.QualifiedByUserId = null;
            }
        }

        if (CrmDataExchangeHelpers.HasMappedField(context, "Status") && parsedStatus.HasValue)
        {
            existing.Status = parsedStatus.Value;
            if (parsedStatus.Value == LeadStatus.Qualified)
            {
                existing.QualificationDecision = QualificationDecision.Qualified;
                existing.QualifiedAtUtc ??= utcNow;
                existing.QualifiedByUserId ??= context.ActorUserId;
                existing.DisqualifiedAtUtc = null;
                existing.DisqualificationReasonCode = null;
                existing.DisqualificationReason = null;
            }
            else if (parsedStatus.Value == LeadStatus.Disqualified)
            {
                existing.QualificationDecision = QualificationDecision.Disqualified;
                existing.DisqualifiedAtUtc ??= utcNow;
                existing.QualifiedAtUtc = null;
                existing.QualifiedByUserId = null;
            }
            else
            {
                existing.QualificationDecision = null;
                existing.QualifiedAtUtc = null;
                existing.QualifiedByUserId = null;
                existing.DisqualifiedAtUtc = null;
                existing.DisqualificationReasonCode = null;
                existing.DisqualificationReason = null;
            }
        }

        existing.ModifiedAt = utcNow;
        existing.ModifiedBy = context.ActorUserId;
    }
}

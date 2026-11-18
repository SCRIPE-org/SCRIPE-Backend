using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Chunk import executor for <see cref="CrmLeadDataExchangeProvider"/>.
/// </summary>
internal static class CrmLeadImportChunkExecutor
{
    public static async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var createdCount = 0;
        var utcNow = DateTime.UtcNow;

        var existingById = await LoadExistingByIdsAsync(db, rows, context);
        var existingByEmail = await LoadExistingByEmailAsync(db, rows, context);

        foreach (var row in rows)
        {
            if (!TryValidateAndResolveRow(row, context, existingById, existingByEmail, out var earlyError,
                    out var title, out var email, out var phone, out var currency, out var existing,
                    out var parsedEstimatedValue, out var parsedStatus, out var parsedDecision))
            {
                outcomes.Add(earlyError!);
                continue;
            }

            if (existing is null)
            {
                var lead = CreateLeadFromRow(row, context, title, email, phone, currency, parsedEstimatedValue, parsedStatus, parsedDecision, utcNow);
                await db.Leads.AddAsync(lead, context.CancellationToken);
                if (email is not null) existingByEmail[email] = lead;

                createdCount++;
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, true, lead.Id, true, row.ExternalKey, null, null, null));
            }
            else
            {
                if (existing.Status == LeadStatus.Converted && (parsedStatus.HasValue || parsedDecision.HasValue))
                {
                    outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "TERMINAL_STATUS_NOT_ALLOWED", "Status", "Converted leads cannot change status or qualification decision via bulk import."));
                    continue;
                }

                ApplyFieldMaskUpdate(existing, row, context, title, email, phone, currency, parsedEstimatedValue, parsedStatus, parsedDecision, utcNow);
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, true, existing.Id, false, row.ExternalKey, null, null, null));
            }
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }

    private static bool TryValidateAndResolveRow(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        Dictionary<Guid, CrmLead> existingById,
        Dictionary<string, CrmLead> existingByEmail,
        out DataExchangeRowOutcome? error,
        out string? title,
        out string? email,
        out string? phone,
        out string? currency,
        out CrmLead? existing,
        out decimal? parsedEstimatedValue,
        out LeadStatus? parsedStatus,
        out QualificationDecision? parsedDecision
    )
    {
        error = null; existing = null; parsedEstimatedValue = null; parsedStatus = null; parsedDecision = null;
        title = CrmDataExchangeHelpers.GetValue(row.Values, "Title");
        var rawEmail = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
        if (!string.IsNullOrWhiteSpace(rawEmail) && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256))
        {
            email = null; phone = null; currency = null;
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_EMAIL", "Email", $"Email '{rawEmail}' is invalid.");
            return false;
        }
        email = CrmDataExchangeHelpers.NormalizeEmail(rawEmail);

        var rawPhone = CrmDataExchangeHelpers.GetValue(row.Values, "Phone");
        if (!CrmDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 40, out var phoneErrCode, out var phoneErrMsg))
        {
            phone = null; currency = null;
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, phoneErrCode, "Phone", phoneErrMsg);
            return false;
        }
        phone = CrmDataExchangeHelpers.NormalizePhone(rawPhone);

        currency = CrmDataExchangeHelpers.GetValue(row.Values, "Currency")?.ToUpperInvariant();
        if (currency is { Length: > 3 })
        {
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "MAX_LENGTH_EXCEEDED", "Currency", $"Currency '{currency}' must be a 3-letter ISO code.");
            return false;
        }

        if (context.Mode != DataExchangeImportMode.Insert)
        {
            if (row.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && existingById.TryGetValue(extId, out var byExt))
                existing = byExt;
            else if (CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && existingById.TryGetValue(rawId, out var byId))
                existing = byId;
        }
        if (existing is null && email is not null && existingByEmail.TryGetValue(email, out var foundByEmail))
            existing = foundByEmail;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
        {
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_NATURAL_KEY", "Email", $"Lead with email '{email}' already exists.");
            return false;
        }
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
        {
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Email", "Matching lead was not found for Update mode.");
            return false;
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "EstimatedValue") is { } evRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseDecimal(evRaw, out var evVal) || evVal < 0m)
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_DECIMAL", "EstimatedValue", "EstimatedValue must be a non-negative decimal value.");
                return false;
            }
            parsedEstimatedValue = evVal;
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "Status") is { } stRaw)
        {
            if (!CrmDataExchangeHelpers.TryResolveEnum<LeadStatus>(stRaw, out var stVal) || stVal == LeadStatus.Converted)
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ENUM_VALUE", "Status", "Status must be New, Working, Qualified, or Disqualified.");
                return false;
            }
            parsedStatus = stVal;
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "QualificationDecision") is { } decRaw)
        {
            if (!CrmDataExchangeHelpers.TryResolveEnum<QualificationDecision>(decRaw, out var decVal))
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ENUM_VALUE", "QualificationDecision", "QualificationDecision must be Qualified or Disqualified.");
                return false;
            }
            parsedDecision = decVal;
        }

        if (parsedStatus.HasValue && parsedDecision.HasValue && (
            (parsedStatus.Value == LeadStatus.Qualified && parsedDecision.Value == QualificationDecision.Disqualified)
            || (parsedStatus.Value == LeadStatus.Disqualified && parsedDecision.Value == QualificationDecision.Qualified)
            || (parsedStatus.Value is LeadStatus.New or LeadStatus.Working && parsedDecision.Value is QualificationDecision.Qualified or QualificationDecision.Disqualified)))
        {
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "CONFLICTING_QUALIFICATION_STATE", "QualificationDecision", "Status and QualificationDecision are mutually inconsistent.");
            return false;
        }

        return true;
    }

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
        var effectiveStatus = parsedStatus
            ?? (parsedDecision == QualificationDecision.Qualified ? LeadStatus.Qualified
                : parsedDecision == QualificationDecision.Disqualified ? LeadStatus.Disqualified : LeadStatus.New);
        var effectiveDecision = parsedDecision
            ?? (effectiveStatus == LeadStatus.Qualified ? QualificationDecision.Qualified
                : effectiveStatus == LeadStatus.Disqualified ? QualificationDecision.Disqualified : (QualificationDecision?)null);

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
            DisqualificationReasonCode = CrmDataExchangeHelpers.GetValue(row.Values, "DisqualificationReasonCode"),
            DisqualificationReason = CrmDataExchangeHelpers.GetValue(row.Values, "DisqualificationReason"),
            QualifiedAtUtc = effectiveStatus == LeadStatus.Qualified ? utcNow : null,
            QualifiedByUserId = effectiveStatus == LeadStatus.Qualified ? context.ActorUserId : null,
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
        if (CrmDataExchangeHelpers.HasMappedField(context, "Title") && title is not null) existing.Title = title;
        if (CrmDataExchangeHelpers.HasMappedField(context, "FirstName")) existing.FirstName = CrmDataExchangeHelpers.GetValue(row.Values, "FirstName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "LastName")) existing.LastName = CrmDataExchangeHelpers.GetValue(row.Values, "LastName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "CompanyName")) existing.CompanyName = CrmDataExchangeHelpers.GetValue(row.Values, "CompanyName");
        if (CrmDataExchangeHelpers.HasMappedField(context, "Email") && email is not null) existing.Email = email;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Phone")) existing.Phone = phone;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Source") && CrmDataExchangeHelpers.GetValue(row.Values, "Source") is { } sourceVal)
        {
            existing.Source = sourceVal;
            existing.SourceCode = sourceVal;
        }
        if (CrmDataExchangeHelpers.HasMappedField(context, "EstimatedValue")) existing.EstimatedValue = parsedEstimatedValue;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Currency")) existing.Currency = currency ?? existing.Currency;
        if (CrmDataExchangeHelpers.HasMappedField(context, "Notes")) existing.Notes = CrmDataExchangeHelpers.GetValue(row.Values, "Notes");
        if (CrmDataExchangeHelpers.HasMappedField(context, "QualificationNotes")) existing.QualificationNotes = CrmDataExchangeHelpers.GetValue(row.Values, "QualificationNotes");
        if (CrmDataExchangeHelpers.HasMappedField(context, "DisqualificationReasonCode")) existing.DisqualificationReasonCode = CrmDataExchangeHelpers.GetValue(row.Values, "DisqualificationReasonCode");
        if (CrmDataExchangeHelpers.HasMappedField(context, "DisqualificationReason")) existing.DisqualificationReason = CrmDataExchangeHelpers.GetValue(row.Values, "DisqualificationReason");

        if (CrmDataExchangeHelpers.HasMappedField(context, "QualificationDecision") && parsedDecision.HasValue)
        {
            existing.QualificationDecision = parsedDecision;
            if (parsedDecision == QualificationDecision.Qualified)
            {
                existing.Status = LeadStatus.Qualified; existing.QualifiedAtUtc ??= utcNow; existing.QualifiedByUserId ??= context.ActorUserId;
                existing.DisqualifiedAtUtc = null; existing.DisqualificationReasonCode = null; existing.DisqualificationReason = null;
            }
            else if (parsedDecision == QualificationDecision.Disqualified)
            {
                existing.Status = LeadStatus.Disqualified; existing.DisqualifiedAtUtc ??= utcNow;
                existing.QualifiedAtUtc = null; existing.QualifiedByUserId = null;
            }
        }

        if (CrmDataExchangeHelpers.HasMappedField(context, "Status") && parsedStatus.HasValue)
        {
            existing.Status = parsedStatus.Value;
            if (parsedStatus.Value == LeadStatus.Qualified)
            {
                existing.QualificationDecision = QualificationDecision.Qualified; existing.QualifiedAtUtc ??= utcNow; existing.QualifiedByUserId ??= context.ActorUserId;
                existing.DisqualifiedAtUtc = null; existing.DisqualificationReasonCode = null; existing.DisqualificationReason = null;
            }
            else if (parsedStatus.Value == LeadStatus.Disqualified)
            {
                existing.QualificationDecision = QualificationDecision.Disqualified; existing.DisqualifiedAtUtc ??= utcNow;
                existing.QualifiedAtUtc = null; existing.QualifiedByUserId = null;
            }
            else
            {
                existing.QualificationDecision = null; existing.QualifiedAtUtc = null; existing.QualifiedByUserId = null;
                existing.DisqualifiedAtUtc = null; existing.DisqualificationReasonCode = null; existing.DisqualificationReason = null;
            }
        }

        existing.ModifiedAt = utcNow;
        existing.ModifiedBy = context.ActorUserId;
    }

    private static async Task<Dictionary<Guid, CrmLead>> LoadExistingByIdsAsync(CRMDbContext db, IReadOnlyList<DataExchangeRowPayload> rows, DataExchangeExecutionContext context)
    {
        var ids = new HashSet<Guid>();
        foreach (var r in rows)
        {
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty) ids.Add(extId);
            if (CrmDataExchangeHelpers.GetValue(r.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && rawId != Guid.Empty) ids.Add(rawId);
        }
        var map = new Dictionary<Guid, CrmLead>();
        foreach (var chunk in ids.Chunk(200))
        {
            var list = chunk.ToList();
            foreach (var l in await db.Leads.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Id)).ToListAsync(context.CancellationToken))
                map[l.Id] = l;
        }
        return map;
    }

    private static async Task<Dictionary<string, CrmLead>> LoadExistingByEmailAsync(CRMDbContext db, IReadOnlyList<DataExchangeRowPayload> rows, DataExchangeExecutionContext context)
    {
        var emails = rows.Select(r => CrmDataExchangeHelpers.NormalizeEmail(CrmDataExchangeHelpers.GetValue(r.Values, "Email")))
            .Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var map = new Dictionary<string, CrmLead>(StringComparer.OrdinalIgnoreCase);
        if (emails.Count == 0) return map;

        var emailVariants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in emails) { emailVariants.Add(e); emailVariants.Add(e.ToLowerInvariant()); emailVariants.Add(e.ToUpperInvariant()); }

        foreach (var chunk in emailVariants.Chunk(200))
        {
            var list = chunk.ToList();
            foreach (var l in await db.Leads.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && x.Email != null && list.Contains(x.Email)).ToListAsync(context.CancellationToken))
            {
                if (!string.IsNullOrWhiteSpace(l.Email)) map.TryAdd(l.Email.Trim(), l);
            }
        }

        var unresolved = emails.Where(e => !map.ContainsKey(e)).ToList();
        if (unresolved.Count > 0)
        {
            foreach (var chunk in unresolved.Select(e => e.ToLowerInvariant()).Distinct(StringComparer.Ordinal).Chunk(200))
            {
                var list = chunk.ToList();
                foreach (var l in await db.Leads.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && x.Email != null && list.Contains(x.Email.ToLower())).ToListAsync(context.CancellationToken))
                {
                    if (!string.IsNullOrWhiteSpace(l.Email)) map.TryAdd(l.Email.Trim(), l);
                }
            }
        }
        return map;
    }
}

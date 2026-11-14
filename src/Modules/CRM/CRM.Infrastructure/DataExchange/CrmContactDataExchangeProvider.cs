using System.Runtime.CompilerServices;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// SCRIPE Data Exchange provider for CRM Commercial Contacts (<c>crm.contact</c>).
/// Parent dependency on <c>crm.account</c> for topological multi-sheet migration.
/// </summary>
public sealed class CrmContactDataExchangeProvider(
    CRMDbContext db,
    ICrmPartyReadService partyReadService,
    ICrmPartyWriteFacade? partyWriteFacade = null
) : IEntityDataExchangeProvider
{
    public string EntityKey => "crm.contact";

    public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        IReadOnlyList<DataExchangeColumnDescriptor> columns =
        [
            CrmDataExchangeHelpers.BuildIdColumn(),
            new("ExternalKey", "Legacy Reference Key", "المفتاح المرجعي", DataExchangeColumnType.String, MaxLength: 200, Aliases: ["external_id", "contact_code"]),
            new("FullNameEn", "Full Name (EN)", "الاسم الكامل (EN)", DataExchangeColumnType.String, IsRequired: true, IsNullable: false, MaxLength: 200, SampleValueEn: "Layla Al-Mansour", Aliases: ["full_name", "name", "contact_name"]),
            new("FullNameAr", "Full Name (AR)", "الاسم الكامل (AR)", DataExchangeColumnType.String, MaxLength: 200, SampleValueAr: "ليلى المنصور", Aliases: ["name_ar"]),
            new("Email", "Email Address", "البريد الإلكتروني", DataExchangeColumnType.Email, IsNaturalKey: true, MaxLength: 256, SampleValueEn: "layla@nassr.sa", Aliases: ["email_address"]),
            new("Phone", "Phone Number", "رقم الهاتف", DataExchangeColumnType.Phone, MaxLength: 40, SampleValueEn: "+966559998877", Aliases: ["phone_number", "mobile"]),
            new("PrimaryAccount", "Primary Account", "الحساب الرئيسي", DataExchangeColumnType.Lookup, LookupEntityKey: "crm.account", SampleValueEn: "Al-Nassr Sports Holding", Aliases: ["account", "account_name", "company"]),
            new("JobTitleSnapshot", "Job Title", "المسمى الوظيفي", DataExchangeColumnType.String, MaxLength: 120, SampleValueEn: "Head of Partnerships", Aliases: ["job_title", "title"]),
            new("DepartmentName", "Department", "القسم", DataExchangeColumnType.String, MaxLength: 120, SampleValueEn: "Commercial", Aliases: ["department"]),
            new("CommercialNotes", "Notes", "ملاحظات", DataExchangeColumnType.String, MaxLength: 2000, Aliases: ["notes"]),
            new("IsActive", "Active", "نشط", DataExchangeColumnType.Bool, SampleValueEn: "true", Aliases: ["is_active", "active"]),
            CrmDataExchangeHelpers.BuildCreatedAtColumn(),
            CrmDataExchangeHelpers.BuildUpdatedAtColumn(),
        ];

        return ValueTask.FromResult(
            new DataExchangeEntityDescriptor(
                EntityKey: EntityKey,
                OwningModule: "CRM",
                DisplayNameEn: "Commercial Contacts",
                DisplayNameAr: "جهات الاتصال التجارية",
                DescriptionEn: "Import and export CRM commercial contacts with parent Account linking.",
                DescriptionAr: "استيراد وتصدير جهات الاتصال التجارية وربطها بالحساب الرئيسي.",
                RequiredFeatureKey: "CRM.Enabled",
                ModuleImportFeatureKey: "CRM.DataImport",
                RequiredImportPermission: "crm.contacts.import",
                RequiredExportPermission: "crm.contacts.export",
                RequiredCreatePermission: "crm.contacts.create",
                RequiredUpdatePermission: "crm.contacts.update",
                RequiredViewPermission: "crm.contacts.read",
                QuotaResourceType: null,
                SupportsBulkAutoCreateLookup: false,
                SupportsIdentityOnboardingModes: false,
                SupportedModes: [DataExchangeImportMode.Insert, DataExchangeImportMode.Update, DataExchangeImportMode.Upsert],
                ParentEntityKeys: ["crm.account"],
                Columns: columns
            )
        );
    }

    public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    )
    {
        var errs = new List<DataExchangeRowValidationError>();
        if (context.Mode != DataExchangeImportMode.Update
            && string.IsNullOrWhiteSpace(CrmDataExchangeHelpers.GetValue(row.Values, "FullNameEn")))
        {
            errs.Add(CrmDataExchangeHelpers.Error(row, "FullNameEn", "REQUIRED_FIELD", "FullNameEn is required."));
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "Email") is { } emailRaw
            && !CrmDataExchangeHelpers.IsValidEmailAddress(emailRaw, 256))
        {
            errs.Add(CrmDataExchangeHelpers.Error(row, "Email", "INVALID_EMAIL", $"Email '{emailRaw}' is invalid."));
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "Phone") is { } phoneRaw
            && !CrmDataExchangeHelpers.TryValidatePhoneNumber(phoneRaw, 40, out var phoneErrCode, out var phoneErrMsg))
        {
            errs.Add(CrmDataExchangeHelpers.Error(row, "Phone", phoneErrCode, phoneErrMsg));
        }

        if (CrmDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeRaw
            && !CrmDataExchangeHelpers.TryParseBool(activeRaw, out _))
        {
            errs.Add(CrmDataExchangeHelpers.Error(row, "IsActive", "INVALID_BOOLEAN", "IsActive must be true or false."));
        }

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errs);
    }

    public async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        if (partyWriteFacade is null)
        {
            foreach (var r in rows)
                outcomes.Add(new DataExchangeRowOutcome(r.RowNumber, false, null, false, r.ExternalKey, "PARTY_FACADE_UNAVAILABLE", "FullNameEn", "PartyKernel write facade is unavailable."));
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var batchItems = new List<BatchPartyEnsureRequestItem>(rows.Count);
        foreach (var row in rows)
        {
            var fullNameEn = CrmDataExchangeHelpers.GetValue(row.Values, "FullNameEn");
            if (string.IsNullOrWhiteSpace(fullNameEn))
                continue;

            var rawEmail = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
            var rawPhone = CrmDataExchangeHelpers.GetValue(row.Values, "Phone");
            if ((rawEmail is not null && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256))
                || (rawPhone is not null && !CrmDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 40, out _, out _)))
            {
                continue;
            }

            var normalizedEmail = CrmDataExchangeHelpers.NormalizeEmail(rawEmail);
            batchItems.Add(
                new BatchPartyEnsureRequestItem(
                    RowNumber: row.RowNumber,
                    Kind: "Person",
                    LegalNameEn: fullNameEn,
                    LegalNameAr: CrmDataExchangeHelpers.GetValue(row.Values, "FullNameAr"),
                    PrimaryEmail: normalizedEmail,
                    PrimaryPhone: CrmDataExchangeHelpers.NormalizePhone(rawPhone),
                    ExternalKey: row.ExternalKey,
                    ReceiptCorrelationKey: CrmDataExchangeHelpers.ComputeStableCorrelationKey(context.TenantId, context.JobId, EntityKey, row.RowNumber, normalizedEmail ?? fullNameEn)
                )
            );
        }

        var ensured = await partyWriteFacade.EnsurePartiesBatchAsync(batchItems, context.CancellationToken);
        var personIds = ensured.Values.Select(v => v.PartyId).Distinct().ToList();
        var existingByPersonId = personIds.Count > 0
            ? (await db.ContactPartyRefs
                .Where(x => !x.IsDeleted && x.TenantId == context.TenantId && personIds.Contains(x.PersonPartyId))
                .ToListAsync(context.CancellationToken))
                .ToDictionary(x => x.PersonPartyId)
            : new Dictionary<Guid, CrmContactPartyRef>();

        var createdCount = 0;
        foreach (var row in rows)
        {
            if (CrmDataExchangeHelpers.GetValue(row.Values, "Email") is { } rawEmail
                && !CrmDataExchangeHelpers.IsValidEmailAddress(rawEmail, 256))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_EMAIL", "Email", $"Email '{rawEmail}' is invalid."));
                continue;
            }

            if (CrmDataExchangeHelpers.GetValue(row.Values, "Phone") is { } rawPhone
                && !CrmDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 40, out var phoneErrCode, out var phoneErrMsg))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, phoneErrCode, "Phone", phoneErrMsg));
                continue;
            }

            if (!ensured.TryGetValue(row.RowNumber, out var partyRes))
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "PARTY_RESOLUTION_FAILED", "FullNameEn", "Unable to ensure PartyKernel person."));
                continue;
            }

            row.ResolvedLookups.TryGetValue("PrimaryAccount", out var accountId);
            Guid? primaryAccountId = accountId != Guid.Empty ? accountId : null;
            if (!primaryAccountId.HasValue && CrmDataExchangeHelpers.GetValue(row.Values, "PrimaryAccount") is { } rawAcc)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "LOOKUP_NOT_FOUND", "PrimaryAccount", $"Primary Account '{rawAcc}' was not found."));
                continue;
            }

            existingByPersonId.TryGetValue(partyRes.PartyId, out var existing);

            if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_CONTACT", "Email", "Commercial contact already exists for this person."));
                continue;
            }

            if (context.Mode == DataExchangeImportMode.Update && existing is null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Email", "Matching commercial contact was not found."));
                continue;
            }

            bool? parsedIsActive = null;
            if (CrmDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeRaw)
            {
                if (!CrmDataExchangeHelpers.TryParseBool(activeRaw, out var activeVal))
                {
                    outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_BOOLEAN", "IsActive", "IsActive must be true or false."));
                    continue;
                }

                parsedIsActive = activeVal;
            }

            if (existing is null)
            {
                var contact = new CrmContactPartyRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = context.TenantId,
                    PersonPartyId = partyRes.PartyId,
                    PrimaryAccountId = primaryAccountId,
                    JobTitleSnapshot = CrmDataExchangeHelpers.GetValue(row.Values, "JobTitleSnapshot"),
                    DepartmentName = CrmDataExchangeHelpers.GetValue(row.Values, "DepartmentName"),
                    CommercialNotes = CrmDataExchangeHelpers.GetValue(row.Values, "CommercialNotes"),
                    OwnerUserId = context.ActorUserId,
                    IsActive = parsedIsActive ?? true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = context.ActorUserId,
                    RowVersion = Guid.NewGuid().ToByteArray(),
                };
                await db.ContactPartyRefs.AddAsync(contact, context.CancellationToken);
                existingByPersonId[partyRes.PartyId] = contact;
                createdCount++;
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, true, contact.Id, true, row.ExternalKey, null, null, null));
            }
            else
            {
                if (CrmDataExchangeHelpers.HasMappedField(context, "PrimaryAccount") && primaryAccountId.HasValue)
                    existing.PrimaryAccountId = primaryAccountId;
                if (CrmDataExchangeHelpers.HasMappedField(context, "JobTitleSnapshot"))
                    existing.JobTitleSnapshot = CrmDataExchangeHelpers.GetValue(row.Values, "JobTitleSnapshot");
                if (CrmDataExchangeHelpers.HasMappedField(context, "DepartmentName"))
                    existing.DepartmentName = CrmDataExchangeHelpers.GetValue(row.Values, "DepartmentName");
                if (CrmDataExchangeHelpers.HasMappedField(context, "CommercialNotes"))
                    existing.CommercialNotes = CrmDataExchangeHelpers.GetValue(row.Values, "CommercialNotes");
                if (CrmDataExchangeHelpers.HasMappedField(context, "IsActive") && parsedIsActive.HasValue)
                    existing.IsActive = parsedIsActive.Value;

                await CrmDataExchangeHelpers.EnsurePartyContactPointsAsync(
                    partyWriteFacade,
                    existing.PersonPartyId,
                    context,
                    row.Values,
                    context.CancellationToken
                );

                existing.ModifiedAt = DateTime.UtcNow;
                existing.ModifiedBy = context.ActorUserId;
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, true, existing.Id, false, row.ExternalKey, null, null, null));
            }
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }

    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        var selected = CrmDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var items = await db.ContactPartyRefs
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.TenantId == query.TenantId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(Math.Clamp(query.MaxRows, 1, 50_000))
            .ToListAsync(ct);

        if (items.Count == 0)
            yield break;

        var needle = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var needSummary = needle is not null || selected is null || selected.Contains("FullNameEn") || selected.Contains("FullNameAr");
        var needContacts = needle is not null || selected is null || selected.Contains("Email") || selected.Contains("Phone");
        var needAccount = needle is not null || selected is null || selected.Contains("PrimaryAccount");

        var personPartyIds = items.Select(x => x.PersonPartyId).Distinct().ToList();
        var summaries = needSummary
            ? await CrmDataExchangeHelpers.BatchResolvePartySummariesAsync(partyReadService, personPartyIds, ct)
            : new Dictionary<Guid, CrmPartyMaskedSummaryDto>();
        var contacts = needContacts
            ? await CrmDataExchangeHelpers.BatchResolvePartyPrimaryContactsAsync(partyReadService, personPartyIds, ct)
            : new Dictionary<Guid, (string? Email, string? Phone)>();
        var accountNames = needAccount
            ? await CrmDataExchangeHelpers.BatchResolveAccountNamesAsync(
                db,
                partyReadService,
                query.TenantId,
                items.Where(x => x.PrimaryAccountId.HasValue).Select(x => x.PrimaryAccountId!.Value),
                ct
            )
            : new Dictionary<Guid, string>();

        foreach (var x in items)
        {
            summaries.TryGetValue(x.PersonPartyId, out var summary);
            contacts.TryGetValue(x.PersonPartyId, out var contact);
            var email = contact.Email;
            var phone = contact.Phone;
            var accountName = x.PrimaryAccountId.HasValue && accountNames.TryGetValue(x.PrimaryAccountId.Value, out var accName)
                ? accName
                : null;

            if (needle is not null)
            {
                var matched =
                    (summary?.LegalNameEn?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (summary?.LegalNameAr?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (email?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (phone?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (accountName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.JobTitleSnapshot?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.DepartmentName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false);
                if (!matched)
                    continue;
            }

            var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Id", x.Id.ToString());
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "FullNameEn", summary?.LegalNameEn);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "FullNameAr", summary?.LegalNameAr);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Email", email);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Phone", phone);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "PrimaryAccount", accountName);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "JobTitleSnapshot", x.JobTitleSnapshot);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "DepartmentName", x.DepartmentName);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "CommercialNotes", x.CommercialNotes);
            CrmDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsActive", x.IsActive ? "true" : "false");
            CrmDataExchangeHelpers.AddAuditTimestampColumns(row, selected, query.RestrictedFields, x.CreatedAt, x.ModifiedAt);
            yield return row;
        }
    }
}

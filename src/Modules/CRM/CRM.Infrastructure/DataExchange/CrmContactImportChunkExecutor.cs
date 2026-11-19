using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Chunk import executor for <see cref="CrmContactDataExchangeProvider"/>.
/// </summary>
internal static class CrmContactImportChunkExecutor
{
    public static async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        CRMDbContext db,
        ICrmPartyReadService partyReadService,
        ICrmPartyWriteFacade? partyWriteFacade,
        string entityKey,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        if (partyWriteFacade is null)
        {
            foreach (var r in rows)
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        r.RowNumber,
                        false,
                        null,
                        false,
                        r.ExternalKey,
                        "PARTY_FACADE_UNAVAILABLE",
                        "FullNameEn",
                        "PartyKernel write facade is unavailable."
                    )
                );
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var (existingByContactId, existingByPersonId, preValidated, failedRows, batchItems) =
            await CrmContactImportPreValidator.PrepareChunkAsync(
                db,
                partyReadService,
                rows,
                context,
                entityKey,
                outcomes
            );

        IReadOnlyDictionary<int, BatchPartyEnsureResultItem> ensured =
            new Dictionary<int, BatchPartyEnsureResultItem>();
        if (batchItems.Count > 0)
            ensured = await partyWriteFacade.EnsurePartiesBatchAsync(
                batchItems,
                context.CancellationToken
            );

        var personIds = ensured
            .Values.Where(v => v.PartyId != Guid.Empty && string.IsNullOrEmpty(v.ErrorCode))
            .Select(v => v.PartyId)
            .Distinct()
            .ToList();
        foreach (var chunk in personIds.Chunk(200))
        {
            foreach (
                var c in await db
                    .ContactPartyRefs.Where(x =>
                        !x.IsDeleted
                        && x.TenantId == context.TenantId
                        && chunk.Contains(x.PersonPartyId)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                existingByPersonId[c.PersonPartyId] = c;
        }
        foreach (var c in existingByContactId.Values)
            existingByPersonId.TryAdd(c.PersonPartyId, c);

        var createdCount = 0;
        var partyUpdates = new List<BatchPartyUpdateRequestItem>();
        var contactUpserts = new List<BatchPartyContactPointRequestItem>();

        foreach (var row in rows)
        {
            if (
                failedRows.Contains(row.RowNumber)
                || !preValidated.TryGetValue(row.RowNumber, out var valid)
            )
                continue;

            var existing = valid.DirectMatch;
            if (existing is null)
            {
                if (!ensured.TryGetValue(row.RowNumber, out var partyRes))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "PARTY_RESOLUTION_FAILED",
                            "FullNameEn",
                            "Unable to ensure PartyKernel person."
                        )
                    );
                    continue;
                }
                if (!string.IsNullOrEmpty(partyRes.ErrorCode) || partyRes.PartyId == Guid.Empty)
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            partyRes.ErrorCode ?? "PARTY_RESOLUTION_FAILED",
                            "FullNameEn",
                            partyRes.ErrorMessage ?? "Unable to ensure PartyKernel person."
                        )
                    );
                    continue;
                }

                existingByPersonId.TryGetValue(partyRes.PartyId, out existing);
                if (existing is null && context.Mode != DataExchangeImportMode.Update)
                {
                    var contact = new CrmContactPartyRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = context.TenantId,
                        PersonPartyId = partyRes.PartyId,
                        PrimaryAccountId = valid.PrimaryAccountId,
                        JobTitleSnapshot = CrmDataExchangeHelpers.GetValue(
                            row.Values,
                            "JobTitleSnapshot"
                        ),
                        DepartmentName = CrmDataExchangeHelpers.GetValue(
                            row.Values,
                            "DepartmentName"
                        ),
                        CommercialNotes = CrmDataExchangeHelpers.GetValue(
                            row.Values,
                            "CommercialNotes"
                        ),
                        OwnerUserId = context.ActorUserId,
                        IsActive = valid.ParsedIsActive ?? true,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = context.ActorUserId,
                        RowVersion = Guid.NewGuid().ToByteArray(),
                    };
                    await db.ContactPartyRefs.AddAsync(contact, context.CancellationToken);
                    existingByPersonId[partyRes.PartyId] = contact;
                    createdCount++;
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            true,
                            contact.Id,
                            true,
                            row.ExternalKey,
                            null,
                            null,
                            null
                        )
                    );
                    continue;
                }
            }

            if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "DUPLICATE_CONTACT",
                        "Email",
                        "Commercial contact already exists for this person."
                    )
                );
                continue;
            }
            if (context.Mode == DataExchangeImportMode.Update && existing is null)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "RECORD_NOT_FOUND",
                        "Email",
                        "Matching commercial contact was not found."
                    )
                );
                continue;
            }

            if (existing is not null)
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
                    existing.DepartmentName = CrmDataExchangeHelpers.GetValue(
                        row.Values,
                        "DepartmentName"
                    );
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
                    partyUpdates.Add(
                        new BatchPartyUpdateRequestItem(
                            existing.PersonPartyId,
                            "Person",
                            valid.FullNameEn,
                            valid.FullNameAr
                        )
                    );
                }

                CrmDataExchangeHelpers.CollectContactPointUpdates(
                    contactUpserts,
                    existing.PersonPartyId,
                    context,
                    row.Values
                );
                existing.ModifiedAt = DateTime.UtcNow;
                existing.ModifiedBy = context.ActorUserId;
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        true,
                        existing.Id,
                        false,
                        row.ExternalKey,
                        null,
                        null,
                        null
                    )
                );
            }
        }

        if (partyUpdates.Count > 0)
            await partyWriteFacade.UpdatePartiesBatchAsync(partyUpdates, context.CancellationToken);
        if (contactUpserts.Count > 0)
            await partyWriteFacade.EnsureContactPointsBatchAsync(
                contactUpserts,
                context.CancellationToken
            );

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }
}

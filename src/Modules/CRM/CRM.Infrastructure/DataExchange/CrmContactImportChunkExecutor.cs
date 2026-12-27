using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Chunk import executor for <see cref="CrmContactDataExchangeProvider"/>.
/// </summary>
internal static partial class CrmContactImportChunkExecutor
{
    public static async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        CRMDbContext db,
        ICrmContactDirectoryReadService contactReadService,
        ICrmContactDirectoryWriteFacade? contactWriteFacade,
        string entityKey,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        ICurrentUser? currentUser = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        if (
            !CrmDataExchangeSecurityHelper.TryValidateImportContext(
                context,
                currentUser,
                visibilityPolicy,
                restrictedFieldsResolver,
                out var enforceVisibility,
                out var callerUserId
            )
        )
            return CrmDataExchangeSecurityHelper.CreateChunkForbiddenResult(rows);

        var expandedRestricted =
            await CrmDataExchangeSecurityHelper.ResolveExpandedRestrictedFieldsAsync(
                restrictedFieldsResolver,
                currentUser,
                "crm.contacts",
                CrmDataExchangeSecurityHelper.ContactAliases,
                context.CancellationToken
            );
        var grantCache = new Dictionary<CrmGrantEntityType, CrmActiveGrants>();

        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        if (contactWriteFacade is null)
        {
            foreach (var r in rows)
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        r.RowNumber,
                        false,
                        null,
                        false,
                        r.ExternalKey,
                        "CONTACT_FACADE_UNAVAILABLE",
                        "FullNameEn",
                        "Contacts write facade is unavailable."
                    )
                );
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var eligibleRows = CrmDataExchangeSecurityHelper.FilterEligibleRowsByWriteFls(
            rows,
            context,
            expandedRestricted,
            CrmDataExchangeSecurityHelper.ContactWriteFieldRules,
            "crm.contacts",
            outcomes
        );

        var (existingByContactId, existingByPersonId, preValidated, failedRows, batchItems) =
            await CrmContactImportPreValidator.PrepareChunkAsync(
                db,
                contactReadService,
                eligibleRows,
                context,
                entityKey,
                outcomes
            );

        var primaryAccountMap = enforceVisibility
            ? await CrmDataExchangeSecurityHelper.LoadVisibleAccountMapAsync(
                db,
                context.TenantId,
                preValidated
                    .Values.Where(v => v.PrimaryAccountId.HasValue)
                    .Select(v => v.PrimaryAccountId!.Value),
                context.CancellationToken
            )
            : null;

        IReadOnlyDictionary<int, BatchContactEnsureResultItem> ensured =
            new Dictionary<int, BatchContactEnsureResultItem>();
        if (batchItems.Count > 0)
            ensured = await contactWriteFacade.EnsureContactsBatchAsync(
                batchItems,
                context.CancellationToken
            );

        var personIds = ensured
            .Values.Where(v => v.ContactId != Guid.Empty && string.IsNullOrEmpty(v.ErrorCode))
            .Select(v => v.ContactId)
            .Distinct()
            .ToList();
        foreach (var chunk in personIds.Chunk(200))
        {
            foreach (
                var c in await db
                    .PersonContactRefs.Where(x =>
                        !x.IsDeleted
                        && x.TenantId == context.TenantId
                        && chunk.Contains(x.PersonContactId)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                existingByPersonId[c.PersonContactId] = c;
        }
        foreach (var c in existingByContactId.Values)
            existingByPersonId.TryAdd(c.PersonContactId, c);

        var createdCount = 0;
        var contactUpdates = new List<BatchContactUpdateRequestItem>();
        var contactUpserts = new List<BatchContactPointRequestItem>();

        foreach (var row in eligibleRows)
        {
            if (
                failedRows.Contains(row.RowNumber)
                || !preValidated.TryGetValue(row.RowNumber, out var valid)
            )
                continue;

            if (
                enforceVisibility
                && valid.PrimaryAccountId.HasValue
                && (
                    !primaryAccountMap!.TryGetValue(valid.PrimaryAccountId.Value, out var pAcc)
                    || !await CrmDataExchangeSecurityHelper.IsRecordVisibleAsync(
                        pAcc,
                        context.TenantId,
                        callerUserId,
                        visibilityPolicy!,
                        CrmGrantEntityType.Account,
                        grantCache,
                        context.CancellationToken
                    )
                )
            )
            {
                outcomes.Add(
                    CrmDataExchangeSecurityHelper.CreateVisibilityDeniedOutcome(
                        row,
                        "PrimaryAccount",
                        "Referenced commercial account is outside caller visibility scope."
                    )
                );
                continue;
            }

            var existing = valid.DirectMatch;
            if (existing is null)
            {
                if (!ensured.TryGetValue(row.RowNumber, out var contactRes))
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            "CONTACT_RESOLUTION_FAILED",
                            "FullNameEn",
                            "Unable to ensure Contacts person."
                        )
                    );
                    continue;
                }
                if (!string.IsNullOrEmpty(contactRes.ErrorCode) || contactRes.ContactId == Guid.Empty)
                {
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            false,
                            null,
                            false,
                            row.ExternalKey,
                            contactRes.ErrorCode ?? "CONTACT_RESOLUTION_FAILED",
                            "FullNameEn",
                            contactRes.ErrorMessage ?? "Unable to ensure Contacts person."
                        )
                    );
                    continue;
                }

                existingByPersonId.TryGetValue(contactRes.ContactId, out existing);
                if (existing is null && context.Mode != DataExchangeImportMode.Update)
                {
                    var contact = new CrmPersonContactRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = context.TenantId,
                        PersonContactId = contactRes.ContactId,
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
                    await db.PersonContactRefs.AddAsync(contact, context.CancellationToken);
                    existingByPersonId[contactRes.ContactId] = contact;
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
                    await CrmDataExchangeSecurityHelper.CheckExistingUpdateAllowedAsync(
                        existing,
                        row,
                        context,
                        enforceVisibility,
                        callerUserId,
                        visibilityPolicy,
                        CrmGrantEntityType.Contact,
                        grantCache,
                        expandedRestricted,
                        CrmDataExchangeSecurityHelper.ContactWriteFieldRules,
                        "crm.contacts",
                        "Email",
                        "Target contact is outside caller visibility scope."
                    ) is
                    { } denyOutcome
                )
                {
                    outcomes.Add(denyOutcome);
                    continue;
                }
                ApplyFieldMaskUpdate(existing, valid, row, context, contactUpdates, contactUpserts);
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

        if (contactUpdates.Count > 0)
            await contactWriteFacade.UpdateContactsBatchAsync(contactUpdates, context.CancellationToken);
        if (contactUpserts.Count > 0)
            await contactWriteFacade.EnsureContactPointsBatchAsync(
                contactUpserts,
                context.CancellationToken
            );

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }
}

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
/// Chunk import executor for <see cref="CrmAccountDataExchangeProvider"/>.
/// </summary>
internal static class CrmAccountImportChunkExecutor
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
                "crm.accounts",
                CrmDataExchangeSecurityHelper.AccountAliases,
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
                        "OrganizationNameEn",
                        "Contacts write facade is unavailable."
                    )
                );
            return new DataExchangeChunkResult(outcomes, 0);
        }

        var eligibleRows = CrmDataExchangeSecurityHelper.FilterEligibleRowsByWriteFls(
            rows,
            context,
            expandedRestricted,
            CrmDataExchangeSecurityHelper.AccountWriteFieldRules,
            "crm.accounts",
            outcomes
        );

        var (existingByAccountId, existingByContactId, preValidated, failedRows, batchItems) =
            await CrmAccountImportPreValidator.PrepareChunkAsync(
                db,
                contactReadService,
                eligibleRows,
                context,
                entityKey,
                outcomes
            );

        IReadOnlyDictionary<int, BatchContactEnsureResultItem> ensured =
            new Dictionary<int, BatchContactEnsureResultItem>();
        if (batchItems.Count > 0)
            ensured = await contactWriteFacade.EnsureContactsBatchAsync(
                batchItems,
                context.CancellationToken
            );

        var canonicalContactIds = ensured
            .Values.Where(v => v.ContactId != Guid.Empty && string.IsNullOrEmpty(v.ErrorCode))
            .Select(v => v.ContactId)
            .Distinct()
            .ToList();
        foreach (var chunk in canonicalContactIds.Chunk(200))
        {
            foreach (
                var acc in await db
                    .AccountContactRefs.Where(x =>
                        !x.IsDeleted && x.TenantId == context.TenantId && chunk.Contains(x.CanonicalContactId)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                existingByContactId[acc.CanonicalContactId] = acc;
        }
        foreach (var acc in existingByAccountId.Values)
            existingByContactId.TryAdd(acc.CanonicalContactId, acc);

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
                            "OrganizationNameEn",
                            "Unable to ensure Contacts organization."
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
                            "OrganizationNameEn",
                            contactRes.ErrorMessage ?? "Unable to ensure Contacts organization."
                        )
                    );
                    continue;
                }

                existingByContactId.TryGetValue(contactRes.ContactId, out existing);
                if (existing is null && context.Mode != DataExchangeImportMode.Update)
                {
                    var acc = new CrmAccountContactRef
                    {
                        Id = Guid.NewGuid(),
                        TenantId = context.TenantId,
                        CanonicalContactId = contactRes.ContactId,
                        ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                        CommercialTierCode = valid.CanonicalTier ?? "Standard",
                        PreferredCurrencyCode = valid.PreferredCurrency ?? "SAR",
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
                    await db.AccountContactRefs.AddAsync(acc, context.CancellationToken);
                    existingByContactId[contactRes.ContactId] = acc;
                    createdCount++;
                    outcomes.Add(
                        new DataExchangeRowOutcome(
                            row.RowNumber,
                            true,
                            acc.Id,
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
                        "DUPLICATE_ACCOUNT",
                        "OrganizationNameEn",
                        "Commercial account already exists for this organization."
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
                        "OrganizationNameEn",
                        "Matching commercial account was not found."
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
                        CrmGrantEntityType.Account,
                        grantCache,
                        expandedRestricted,
                        CrmDataExchangeSecurityHelper.AccountWriteFieldRules,
                        "crm.accounts",
                        "OrganizationNameEn",
                        "Target commercial account is outside caller visibility scope."
                    ) is
                    { } denyOutcome
                )
                {
                    outcomes.Add(denyOutcome);
                    continue;
                }
                if (
                    CrmDataExchangeHelpers.HasMappedField(context, "CommercialTierCode")
                    && valid.CanonicalTier is not null
                )
                    existing.CommercialTierCode = valid.CanonicalTier;
                if (
                    CrmDataExchangeHelpers.HasMappedField(context, "PreferredCurrencyCode")
                    && valid.PreferredCurrency is not null
                )
                    existing.PreferredCurrencyCode = valid.PreferredCurrency;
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
                        CrmDataExchangeHelpers.HasMappedField(context, "OrganizationNameEn")
                        && !string.IsNullOrWhiteSpace(valid.OrgNameEn)
                    )
                    || (
                        CrmDataExchangeHelpers.HasMappedField(context, "OrganizationNameAr")
                        && valid.OrgNameAr is not null
                    )
                )
                {
                    contactUpdates.Add(
                        new BatchContactUpdateRequestItem(
                            existing.CanonicalContactId,
                            "Organization",
                            valid.OrgNameEn,
                            valid.OrgNameAr
                        )
                    );
                }

                CrmDataExchangeHelpers.CollectContactPointUpdates(
                    contactUpserts,
                    existing.CanonicalContactId,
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

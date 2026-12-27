using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Chunk import executor for <see cref="CrmOpportunityDataExchangeProvider"/>.
/// </summary>
internal static partial class CrmOpportunityImportChunkExecutor
{
    public static async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        CRMDbContext db,
        ICrmPipelineRepository pipelineRepository,
        IFeatureChecker? featureChecker,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        ICurrentUser? currentUser = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        IIdEncryptionService? idEncryption = null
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
        {
            return CrmDataExchangeSecurityHelper.CreateChunkForbiddenResult(rows);
        }

        var expandedRestricted =
            await CrmDataExchangeSecurityHelper.ResolveExpandedRestrictedFieldsAsync(
                restrictedFieldsResolver,
                currentUser,
                "crm.opportunities",
                CrmDataExchangeSecurityHelper.OpportunityAliases,
                context.CancellationToken
            );
        var grantCache = new Dictionary<CrmGrantEntityType, CrmActiveGrants>();

        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var defaultPipeline = await pipelineRepository.EnsureDefaultPipelineAsync(
            context.CancellationToken
        );
        var tenantPipelines = await db
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .AsSplitQuery()
            .Where(p => p.TenantId == context.TenantId && !p.IsDeleted)
            .ToListAsync(context.CancellationToken);
        var pipelinesById = tenantPipelines.ToDictionary(p => p.Id);
        pipelinesById.TryAdd(defaultPipeline.Id, defaultPipeline);

        var existingById = await LoadExistingByIdsAsync(db, rows, context, idEncryption);
        var existingByTitle = await LoadExistingByTitleAsync(db, rows, context);
        var accountMap = await LoadAccountMapAsync(db, rows, context);
        var leadMap = await LoadLeadMapAsync(db, rows, context);

        var createdCount = 0;
        var utcNow = DateTime.UtcNow;

        foreach (var row in rows)
        {
            var title = CrmDataExchangeHelpers.GetValue(row.Values, "Title")?.Trim();

            var (resolvedOk, accountId, leadId, canonicalContactId, lookupErr) =
                await TryResolveVisibleAccountAndLeadAsync(
                    row,
                    context,
                    enforceVisibility,
                    callerUserId,
                    visibilityPolicy,
                    grantCache,
                    accountMap,
                    leadMap
                );
            if (!resolvedOk)
            {
                outcomes.Add(lookupErr!);
                continue;
            }

            CrmOpportunity? existing = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (
                    row.ResolvedLookups.TryGetValue("ExternalKey", out var extId)
                    && existingById.TryGetValue(extId, out var byExt)
                )
                    existing = byExt;
                else if (
                    CrmDataExchangeHelpers.TryResolveEntityId(
                        row.Values,
                        idEncryption,
                        out var resolvedId
                    ) && existingById.TryGetValue(resolvedId, out var byId)
                )
                    existing = byId;
            }
            if (existing is null && title is not null)
                existingByTitle.TryGetValue(title, out existing);

            if (
                existing is not null
                && enforceVisibility
                && !await CrmDataExchangeSecurityHelper.IsRecordVisibleAsync(
                    existing,
                    context.TenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Opportunity,
                    grantCache,
                    context.CancellationToken
                )
            )
            {
                outcomes.Add(
                    CrmDataExchangeSecurityHelper.CreateVisibilityDeniedOutcome(
                        row,
                        "Title",
                        "Target opportunity is outside caller visibility scope."
                    )
                );
                continue;
            }

            if (
                CrmDataExchangeSecurityHelper.FindRestrictedWriteColumn(
                    row,
                    context,
                    existing is not null,
                    expandedRestricted,
                    CrmDataExchangeSecurityHelper.OpportunityWriteFieldRules
                ) is
                { } restrictedCol
            )
            {
                outcomes.Add(
                    CrmDataExchangeSecurityHelper.CreateFieldRestrictedOutcome(
                        row,
                        restrictedCol,
                        "crm.opportunities"
                    )
                );
                continue;
            }

            if (existing is null && title is null)
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        context.Mode == DataExchangeImportMode.Update
                            ? "RECORD_NOT_FOUND"
                            : "REQUIRED_FIELD",
                        "Title",
                        context.Mode == DataExchangeImportMode.Update
                            ? "Matching opportunity was not found."
                            : "Title is required."
                    )
                );
                continue;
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
                        "DUPLICATE_NATURAL_KEY",
                        "Title",
                        $"Opportunity '{title}' already exists."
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
                        "Title",
                        "Matching opportunity was not found."
                    )
                );
                continue;
            }

            if (
                !TryParseOpportunityScalars(
                    row,
                    context,
                    out var scalarError,
                    out var parsedAmount,
                    out var parsedCloseDate,
                    out var parsedDealKind,
                    out var parsedSolutionFit,
                    out var currency
                )
            )
            {
                outcomes.Add(scalarError!);
                continue;
            }

            if (existing is null)
            {
                var outcome = await CrmOpportunityImportUpsertHelper.TryCreateOpportunityAsync(
                    db,
                    featureChecker,
                    row,
                    context,
                    defaultPipeline,
                    tenantPipelines,
                    existingById,
                    existingByTitle,
                    title!,
                    accountId,
                    leadId,
                    canonicalContactId,
                    parsedDealKind,
                    parsedAmount,
                    currency,
                    parsedCloseDate,
                    parsedSolutionFit,
                    utcNow
                );
                if (outcome.Success)
                    createdCount++;
                outcomes.Add(outcome);
            }
            else
            {
                var outcome = await CrmOpportunityImportUpsertHelper.TryUpdateOpportunityAsync(
                    db,
                    row,
                    context,
                    existing,
                    defaultPipeline,
                    pipelinesById,
                    title,
                    accountId,
                    leadId,
                    canonicalContactId,
                    parsedDealKind,
                    parsedAmount,
                    currency,
                    parsedCloseDate,
                    parsedSolutionFit,
                    utcNow,
                    currentUser
                );
                outcomes.Add(outcome);
            }
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }
}

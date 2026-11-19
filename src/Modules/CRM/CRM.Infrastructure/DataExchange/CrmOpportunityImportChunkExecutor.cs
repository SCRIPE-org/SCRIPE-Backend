using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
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
        DataExchangeExecutionContext context
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var defaultPipeline = await pipelineRepository.EnsureDefaultPipelineAsync(
            context.CancellationToken
        );
        var tenantPipelines = await db
            .Pipelines.AsNoTracking()
            .Include(p => p.Stages)
            .Where(p => p.TenantId == context.TenantId && !p.IsDeleted)
            .ToListAsync(context.CancellationToken);
        var pipelinesById = tenantPipelines.ToDictionary(p => p.Id);
        pipelinesById.TryAdd(defaultPipeline.Id, defaultPipeline);

        var existingById = await LoadExistingByIdsAsync(db, rows, context);
        var existingByTitle = await LoadExistingByTitleAsync(db, rows, context);
        var accountPartyMap = await LoadAccountPartyMapAsync(db, rows, context);

        var createdCount = 0;
        var utcNow = DateTime.UtcNow;

        foreach (var row in rows)
        {
            var title = CrmDataExchangeHelpers.GetValue(row.Values, "Title")?.Trim();

            Guid? accountId =
                row.ResolvedLookups.TryGetValue("Account", out var aid) && aid != Guid.Empty
                    ? aid
                    : null;
            if (
                !accountId.HasValue
                && CrmDataExchangeHelpers.GetValue(row.Values, "Account") is { } rawAcc
            )
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Account",
                        $"Account '{rawAcc}' was not found."
                    )
                );
                continue;
            }

            Guid? leadId =
                row.ResolvedLookups.TryGetValue("Lead", out var lid) && lid != Guid.Empty
                    ? lid
                    : null;
            if (
                !leadId.HasValue
                && CrmDataExchangeHelpers.GetValue(row.Values, "Lead") is { } rawLead
            )
            {
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "LOOKUP_NOT_FOUND",
                        "Lead",
                        $"Lead '{rawLead}' was not found."
                    )
                );
                continue;
            }

            Guid? partyId =
                accountId.HasValue && accountPartyMap.TryGetValue(accountId.Value, out var pid)
                    ? pid
                    : null;
            CrmOpportunity? existing = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (
                    row.ResolvedLookups.TryGetValue("ExternalKey", out var extId)
                    && existingById.TryGetValue(extId, out var byExt)
                )
                    existing = byExt;
                else if (
                    CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr
                    && Guid.TryParse(idStr, out var rawId)
                    && existingById.TryGetValue(rawId, out var byId)
                )
                    existing = byId;
            }
            if (existing is null && title is not null)
                existingByTitle.TryGetValue(title, out existing);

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
                    partyId,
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
                    partyId,
                    parsedDealKind,
                    parsedAmount,
                    currency,
                    parsedCloseDate,
                    parsedSolutionFit,
                    utcNow
                );
                outcomes.Add(outcome);
            }
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }
}

using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Chunk import executor for <see cref="CrmOpportunityDataExchangeProvider"/>.
/// </summary>
internal static class CrmOpportunityImportChunkExecutor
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
        var defaultPipeline = await pipelineRepository.EnsureDefaultPipelineAsync(context.CancellationToken);
        var tenantPipelines = await db.Pipelines.AsNoTracking().Include(p => p.Stages)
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

            Guid? accountId = row.ResolvedLookups.TryGetValue("Account", out var aid) && aid != Guid.Empty ? aid : null;
            if (!accountId.HasValue && CrmDataExchangeHelpers.GetValue(row.Values, "Account") is { } rawAcc)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "LOOKUP_NOT_FOUND", "Account", $"Account '{rawAcc}' was not found."));
                continue;
            }

            Guid? leadId = row.ResolvedLookups.TryGetValue("Lead", out var lid) && lid != Guid.Empty ? lid : null;
            if (!leadId.HasValue && CrmDataExchangeHelpers.GetValue(row.Values, "Lead") is { } rawLead)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "LOOKUP_NOT_FOUND", "Lead", $"Lead '{rawLead}' was not found."));
                continue;
            }

            Guid? partyId = accountId.HasValue && accountPartyMap.TryGetValue(accountId.Value, out var pid) ? pid : null;
            CrmOpportunity? existing = null;
            if (context.Mode != DataExchangeImportMode.Insert)
            {
                if (row.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && existingById.TryGetValue(extId, out var byExt))
                    existing = byExt;
                else if (CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && existingById.TryGetValue(rawId, out var byId))
                    existing = byId;
            }
            if (existing is null && title is not null)
                existingByTitle.TryGetValue(title, out existing);

            if (existing is null && title is null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, context.Mode == DataExchangeImportMode.Update ? "RECORD_NOT_FOUND" : "REQUIRED_FIELD", "Title", context.Mode == DataExchangeImportMode.Update ? "Matching opportunity was not found." : "Title is required."));
                continue;
            }
            if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_NATURAL_KEY", "Title", $"Opportunity '{title}' already exists."));
                continue;
            }
            if (context.Mode == DataExchangeImportMode.Update && existing is null)
            {
                outcomes.Add(new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Title", "Matching opportunity was not found."));
                continue;
            }

            if (!TryParseOpportunityScalars(row, context, out var scalarError, out var parsedAmount, out var parsedCloseDate, out var parsedDealKind, out var parsedSolutionFit, out var currency))
            {
                outcomes.Add(scalarError!);
                continue;
            }

            if (existing is null)
            {
                var outcome = await CrmOpportunityImportUpsertHelper.TryCreateOpportunityAsync(
                    db, featureChecker, row, context, defaultPipeline, tenantPipelines, existingById, existingByTitle,
                    title!, accountId, leadId, partyId, parsedDealKind, parsedAmount, currency, parsedCloseDate, parsedSolutionFit, utcNow
                );
                if (outcome.Success) createdCount++;
                outcomes.Add(outcome);
            }
            else
            {
                var outcome = await CrmOpportunityImportUpsertHelper.TryUpdateOpportunityAsync(
                    db, row, context, existing, defaultPipeline, pipelinesById, title,
                    accountId, leadId, partyId, parsedDealKind, parsedAmount, currency, parsedCloseDate, parsedSolutionFit, utcNow
                );
                outcomes.Add(outcome);
            }
        }

        await db.SaveChangesAsync(context.CancellationToken);
        return new DataExchangeChunkResult(outcomes, createdCount);
    }

    private static bool TryParseOpportunityScalars(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        out DataExchangeRowOutcome? error,
        out decimal? parsedAmount,
        out DateTime? parsedCloseDate,
        out DealKind? parsedDealKind,
        out bool? parsedSolutionFit,
        out string? currency
    )
    {
        parsedAmount = null; parsedCloseDate = null; parsedDealKind = null; parsedSolutionFit = null; currency = null; error = null;

        if (CrmDataExchangeHelpers.GetValue(row.Values, "EstimatedAmount") is { } amtRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseDecimal(amtRaw, out var amtVal) || amtVal < 0m)
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_DECIMAL", "EstimatedAmount", "EstimatedAmount must be a non-negative decimal value.");
                return false;
            }
            parsedAmount = amtVal;
        }
        if (CrmDataExchangeHelpers.GetValue(row.Values, "ExpectedCloseDate") is { } closeRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseUtcDateTime(closeRaw, context.TimeZoneId, out var dt))
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_DATE", "ExpectedCloseDate", "ExpectedCloseDate is not a valid date.");
                return false;
            }
            parsedCloseDate = dt;
        }
        if (CrmDataExchangeHelpers.GetValue(row.Values, "DealKind") is { } dkRaw)
        {
            if (!CrmDataExchangeHelpers.TryResolveEnum<DealKind>(dkRaw, out var dkVal))
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ENUM_VALUE", "DealKind", "DealKind must be NewBusiness, Expansion, Renewal, or Services.");
                return false;
            }
            parsedDealKind = dkVal;
        }
        if (CrmDataExchangeHelpers.GetValue(row.Values, "SolutionFitConfirmed") is { } fitRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseBool(fitRaw, out var fitVal))
            {
                error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_BOOLEAN", "SolutionFitConfirmed", "SolutionFitConfirmed must be true or false.");
                return false;
            }
            parsedSolutionFit = fitVal;
        }

        currency = CrmDataExchangeHelpers.GetValue(row.Values, "CurrencyCode")?.ToUpperInvariant();
        if (currency is { Length: > 3 })
        {
            error = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "MAX_LENGTH_EXCEEDED", "CurrencyCode", $"CurrencyCode '{currency}' must be a 3-letter ISO code.");
            return false;
        }

        return true;
    }

    private static async Task<Dictionary<Guid, CrmOpportunity>> LoadExistingByIdsAsync(CRMDbContext db, IReadOnlyList<DataExchangeRowPayload> rows, DataExchangeExecutionContext context)
    {
        var ids = new HashSet<Guid>();
        foreach (var r in rows)
        {
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty) ids.Add(extId);
            if (CrmDataExchangeHelpers.GetValue(r.Values, "Id") is { } idStr && Guid.TryParse(idStr, out var rawId) && rawId != Guid.Empty) ids.Add(rawId);
        }

        var map = new Dictionary<Guid, CrmOpportunity>();
        foreach (var chunk in ids.Chunk(200))
        {
            var list = chunk.ToList();
            foreach (var o in await db.Opportunities.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Id)).ToListAsync(context.CancellationToken))
                map[o.Id] = o;
        }
        return map;
    }

    private static async Task<Dictionary<string, CrmOpportunity>> LoadExistingByTitleAsync(CRMDbContext db, IReadOnlyList<DataExchangeRowPayload> rows, DataExchangeExecutionContext context)
    {
        var cleanTitles = rows.Select(r => CrmDataExchangeHelpers.GetValue(r.Values, "Title")?.Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var map = new Dictionary<string, CrmOpportunity>(StringComparer.OrdinalIgnoreCase);
        if (cleanTitles.Count == 0) return map;

        foreach (var chunk in CrmLeadAndDealLookupResolver.BuildCaseVariants(cleanTitles).Chunk(200))
        {
            var list = chunk.ToList();
            foreach (var o in await db.Opportunities.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Title)).ToListAsync(context.CancellationToken))
                map.TryAdd(o.Title.Trim(), o);
        }

        var unresolved = cleanTitles.Where(t => !map.ContainsKey(t)).ToList();
        if (unresolved.Count > 0)
        {
            foreach (var chunk in unresolved.Select(t => t.ToLowerInvariant()).Distinct(StringComparer.Ordinal).Chunk(200))
            {
                var list = chunk.ToList();
                foreach (var o in await db.Opportunities.Where(x => !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Title.ToLower())).ToListAsync(context.CancellationToken))
                    map.TryAdd(o.Title.Trim(), o);
            }
        }
        return map;
    }

    private static async Task<Dictionary<Guid, Guid>> LoadAccountPartyMapAsync(CRMDbContext db, IReadOnlyList<DataExchangeRowPayload> rows, DataExchangeExecutionContext context)
    {
        var accIds = rows.Select(r => r.ResolvedLookups.TryGetValue("Account", out var aid) ? aid : Guid.Empty)
            .Where(id => id != Guid.Empty).Distinct().ToList();
        var map = new Dictionary<Guid, Guid>();
        foreach (var chunk in accIds.Chunk(200))
        {
            foreach (var a in await db.AccountPartyRefs.AsNoTracking().Where(a => !a.IsDeleted && a.TenantId == context.TenantId && chunk.Contains(a.Id)).Select(a => new { a.Id, a.PartyId }).ToListAsync(context.CancellationToken))
                map[a.Id] = a.PartyId;
        }
        return map;
    }
}

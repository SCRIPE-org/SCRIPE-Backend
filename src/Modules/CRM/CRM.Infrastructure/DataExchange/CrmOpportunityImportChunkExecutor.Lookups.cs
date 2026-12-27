using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Scalar parsing and batch entity lookup helpers for <see cref="CrmOpportunityImportChunkExecutor"/>.
/// </summary>
internal static partial class CrmOpportunityImportChunkExecutor
{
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
        parsedAmount = null;
        parsedCloseDate = null;
        parsedDealKind = null;
        parsedSolutionFit = null;
        currency = null;
        error = null;

        if (CrmDataExchangeHelpers.GetValue(row.Values, "EstimatedAmount") is { } amtRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseDecimal(amtRaw, out var amtVal) || amtVal < 0m)
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_DECIMAL",
                    "EstimatedAmount",
                    "EstimatedAmount must be a non-negative decimal value."
                );
                return false;
            }
            parsedAmount = amtVal;
        }
        if (CrmDataExchangeHelpers.GetValue(row.Values, "ExpectedCloseDate") is { } closeRaw)
        {
            if (
                !CrmDataExchangeHelpers.TryParseUtcDateTime(
                    closeRaw,
                    context.TimeZoneId,
                    out var dt
                )
            )
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_DATE",
                    "ExpectedCloseDate",
                    "ExpectedCloseDate is not a valid date."
                );
                return false;
            }
            parsedCloseDate = dt;
        }
        if (CrmDataExchangeHelpers.GetValue(row.Values, "DealKind") is { } dkRaw)
        {
            if (!CrmDataExchangeHelpers.TryResolveEnum<DealKind>(dkRaw, out var dkVal))
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_ENUM_VALUE",
                    "DealKind",
                    "DealKind must be NewBusiness, Expansion, Renewal, or Services."
                );
                return false;
            }
            parsedDealKind = dkVal;
        }
        if (CrmDataExchangeHelpers.GetValue(row.Values, "SolutionFitConfirmed") is { } fitRaw)
        {
            if (!CrmDataExchangeHelpers.TryParseBool(fitRaw, out var fitVal))
            {
                error = new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_BOOLEAN",
                    "SolutionFitConfirmed",
                    "SolutionFitConfirmed must be true or false."
                );
                return false;
            }
            parsedSolutionFit = fitVal;
        }

        currency = CrmDataExchangeHelpers.GetValue(row.Values, "CurrencyCode")?.ToUpperInvariant();
        if (currency is { Length: > 3 })
        {
            error = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "MAX_LENGTH_EXCEEDED",
                "CurrencyCode",
                $"CurrencyCode '{currency}' must be a 3-letter ISO code."
            );
            return false;
        }

        return true;
    }

    private static async Task<Dictionary<Guid, CrmOpportunity>> LoadExistingByIdsAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        IIdEncryptionService? idEncryption
    )
    {
        var ids = new HashSet<Guid>();
        foreach (var r in rows)
        {
            if (r.ResolvedLookups.TryGetValue("ExternalKey", out var extId) && extId != Guid.Empty)
                ids.Add(extId);
            if (
                CrmDataExchangeHelpers.TryResolveEntityId(
                    r.Values,
                    idEncryption,
                    out var resolvedId
                )
            )
                ids.Add(resolvedId);
        }

        var map = new Dictionary<Guid, CrmOpportunity>();
        foreach (var chunk in ids.Chunk(200))
        {
            var list = chunk.ToList();
            foreach (
                var o in await db
                    .Opportunities.Where(x =>
                        !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Id)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                map[o.Id] = o;
        }
        return map;
    }

    private static async Task<Dictionary<string, CrmOpportunity>> LoadExistingByTitleAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var cleanTitles = rows.Select(r =>
                CrmDataExchangeHelpers.GetValue(r.Values, "Title")?.Trim()
            )
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var map = new Dictionary<string, CrmOpportunity>(StringComparer.OrdinalIgnoreCase);
        if (cleanTitles.Count == 0)
            return map;

        foreach (
            var chunk in CrmLeadAndDealLookupResolver.BuildCaseVariants(cleanTitles).Chunk(200)
        )
        {
            var list = chunk.ToList();
            foreach (
                var o in await db
                    .Opportunities.Where(x =>
                        !x.IsDeleted && x.TenantId == context.TenantId && list.Contains(x.Title)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                map.TryAdd(o.Title.Trim(), o);
        }

        var unresolved = cleanTitles.Where(t => !map.ContainsKey(t)).ToList();
        if (unresolved.Count > 0)
        {
            foreach (
                var chunk in unresolved
                    .Select(t => t.ToLowerInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .Chunk(200)
            )
            {
                var list = chunk.ToList();
                foreach (
                    var o in await db
                        .Opportunities.Where(x =>
                            !x.IsDeleted
                            && x.TenantId == context.TenantId
                            && list.Contains(x.Title.ToLower())
                        )
                        .ToListAsync(context.CancellationToken)
                )
                    map.TryAdd(o.Title.Trim(), o);
            }
        }
        return map;
    }

    private static async Task<Dictionary<Guid, CrmAccountContactRef>> LoadAccountMapAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var accIds = rows.Select(r =>
                r.ResolvedLookups.TryGetValue("Account", out var aid) ? aid : Guid.Empty
            )
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var map = new Dictionary<Guid, CrmAccountContactRef>();
        foreach (var chunk in accIds.Chunk(200))
        {
            foreach (
                var a in await db
                    .AccountContactRefs.AsNoTracking()
                    .Where(a =>
                        !a.IsDeleted && a.TenantId == context.TenantId && chunk.Contains(a.Id)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                map[a.Id] = a;
        }
        return map;
    }

    private static async Task<Dictionary<Guid, CrmLead>> LoadLeadMapAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        var leadIds = rows.Select(r =>
                r.ResolvedLookups.TryGetValue("Lead", out var lid) ? lid : Guid.Empty
            )
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var map = new Dictionary<Guid, CrmLead>();
        foreach (var chunk in leadIds.Chunk(200))
        {
            foreach (
                var l in await db
                    .Leads.AsNoTracking()
                    .Where(l =>
                        !l.IsDeleted && l.TenantId == context.TenantId && chunk.Contains(l.Id)
                    )
                    .ToListAsync(context.CancellationToken)
            )
                map[l.Id] = l;
        }
        return map;
    }
}

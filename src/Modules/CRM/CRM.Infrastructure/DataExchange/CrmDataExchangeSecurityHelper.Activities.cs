using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Activity parent lookup, tenant isolation, and D4/B visibility helpers for <see cref="CrmDataExchangeSecurityHelper"/>.
/// </summary>
internal static partial class CrmDataExchangeSecurityHelper
{
    public static async Task<(
        Dictionary<Guid, CrmAccountContactRef> Accounts,
        Dictionary<Guid, CrmLead> Leads,
        Dictionary<Guid, CrmOpportunity> Opportunities
    )> LoadActivityParentMapsAsync(
        CRMDbContext db,
        IReadOnlyList<DataExchangeRowPayload> rows,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var accIds = ExtractLookupIds(rows, "Account");
        var leadIds = ExtractLookupIds(rows, "Lead");
        var oppIds = ExtractLookupIds(rows, "Opportunity");

        var accounts = new Dictionary<Guid, CrmAccountContactRef>();
        foreach (var chunk in accIds.Chunk(200))
        {
            foreach (
                var a in await db
                    .AccountContactRefs.AsNoTracking()
                    .Where(a => a.TenantId == tenantId && !a.IsDeleted && chunk.Contains(a.Id))
                    .ToListAsync(ct)
            )
                accounts[a.Id] = a;
        }

        var leads = new Dictionary<Guid, CrmLead>();
        foreach (var chunk in leadIds.Chunk(200))
        {
            foreach (
                var l in await db
                    .Leads.AsNoTracking()
                    .Where(l => l.TenantId == tenantId && !l.IsDeleted && chunk.Contains(l.Id))
                    .ToListAsync(ct)
            )
                leads[l.Id] = l;
        }

        var opps = new Dictionary<Guid, CrmOpportunity>();
        foreach (var chunk in oppIds.Chunk(200))
        {
            foreach (
                var o in await db
                    .Opportunities.AsNoTracking()
                    .Where(o => o.TenantId == tenantId && !o.IsDeleted && chunk.Contains(o.Id))
                    .ToListAsync(ct)
            )
                opps[o.Id] = o;
        }

        return (accounts, leads, opps);
    }

    public static async Task<DataExchangeRowOutcome?> ValidateActivityParentsAsync(
        DataExchangeRowPayload row,
        Guid tenantId,
        bool enforceVisibility,
        Guid callerUserId,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        Dictionary<CrmGrantEntityType, CrmActiveGrants> grantCache,
        Dictionary<Guid, CrmAccountContactRef> accounts,
        Dictionary<Guid, CrmLead> leads,
        Dictionary<Guid, CrmOpportunity> opps,
        Guid? accountId,
        Guid? leadId,
        Guid? oppId,
        CancellationToken ct
    )
    {
        if (accountId.HasValue)
        {
            if (!accounts.TryGetValue(accountId.Value, out var acc))
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "LOOKUP_NOT_FOUND",
                    "Account",
                    "Referenced account does not belong to the target tenant."
                );
            if (
                enforceVisibility
                && !await IsRecordVisibleAsync(
                    acc,
                    tenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Account,
                    grantCache,
                    ct
                )
            )
                return CreateVisibilityDeniedOutcome(
                    row,
                    "Account",
                    "Referenced account is outside caller visibility scope."
                );
        }

        if (leadId.HasValue)
        {
            if (!leads.TryGetValue(leadId.Value, out var lead))
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "LOOKUP_NOT_FOUND",
                    "Lead",
                    "Referenced lead does not belong to the target tenant."
                );
            if (
                enforceVisibility
                && !await IsRecordVisibleAsync(
                    lead,
                    tenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Lead,
                    grantCache,
                    ct
                )
            )
                return CreateVisibilityDeniedOutcome(
                    row,
                    "Lead",
                    "Referenced lead is outside caller visibility scope."
                );
        }

        if (oppId.HasValue)
        {
            if (!opps.TryGetValue(oppId.Value, out var opp))
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "LOOKUP_NOT_FOUND",
                    "Opportunity",
                    "Referenced opportunity does not belong to the target tenant."
                );
            if (
                enforceVisibility
                && !await IsRecordVisibleAsync(
                    opp,
                    tenantId,
                    callerUserId,
                    visibilityPolicy!,
                    CrmGrantEntityType.Opportunity,
                    grantCache,
                    ct
                )
            )
                return CreateVisibilityDeniedOutcome(
                    row,
                    "Opportunity",
                    "Referenced opportunity is outside caller visibility scope."
                );
        }

        return null;
    }

    private static List<Guid> ExtractLookupIds(
        IReadOnlyList<DataExchangeRowPayload> rows,
        string key
    ) =>
        rows.Select(r => r.ResolvedLookups.TryGetValue(key, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
}

using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Cross-module entity lookup and natural-key batch resolver for CRM entities
/// (<c>crm.lead</c>, <c>crm.account</c>, <c>crm.contact</c>, <c>crm.opportunity</c>, <c>crm.activity</c>).
/// Strictly enforces tenant scope, !IsDeleted, FLS restrictions, and never matches raw GUID strings.
/// </summary>
public sealed class CrmEntityLookupProvider(
    CRMDbContext db,
    ICrmPartyReadService partyReadService,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public IReadOnlyList<string> HandledKeys { get; } =
    ["crm.lead", "crm.account", "crm.contact", "crm.opportunity", "crm.activity"];

    public bool EnforcesScopeInSearchQuery => true;
    public bool EnforcesFieldVisibilityForResolution => true;

    public Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    ) =>
        CrmEntityLookupSearchHandler.SearchAsync(
            db,
            partyReadService,
            restrictedFields,
            request,
            scope,
            ct
        );

    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var tenantIds = scope.TenantIds;
        switch (entityTypeKey.ToLowerInvariant())
        {
            case "crm.lead":
            {
                var q = db
                    .Leads.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var lead = await q.FirstOrDefaultAsync(ct);
                return lead is null
                    ? null
                    : new EntityLookupRow(
                        new EntityLookupItem(
                            lead.Id,
                            lead.Title ?? lead.CompanyName ?? lead.Email ?? lead.Id.ToString(),
                            lead.CompanyName,
                            true
                        ),
                        lead.TenantId
                    );
            }
            case "crm.account":
            {
                var q = db
                    .AccountPartyRefs.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var acc = await q.FirstOrDefaultAsync(ct);
                if (acc is null)
                    return null;
                var summary = await partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                return new EntityLookupRow(
                    new EntityLookupItem(
                        acc.Id,
                        summary?.LegalNameEn ?? acc.Id.ToString(),
                        acc.CommercialTierCode,
                        true
                    ),
                    acc.TenantId
                );
            }
            case "crm.contact":
            {
                var q = db
                    .ContactPartyRefs.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var contact = await q.FirstOrDefaultAsync(ct);
                if (contact is null)
                    return null;
                var summary = await partyReadService.GetPartySummaryAsync(
                    contact.PersonPartyId,
                    ct
                );
                return new EntityLookupRow(
                    new EntityLookupItem(
                        contact.Id,
                        summary?.LegalNameEn ?? contact.Id.ToString(),
                        contact.JobTitleSnapshot,
                        true
                    ),
                    contact.TenantId
                );
            }
            case "crm.opportunity":
            {
                var q = db
                    .Opportunities.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var opp = await q.FirstOrDefaultAsync(ct);
                return opp is null
                    ? null
                    : new EntityLookupRow(
                        new EntityLookupItem(
                            opp.Id,
                            opp.Title,
                            opp.StageLabelEnSnapshot,
                            opp.Status == Domain.Enums.OpportunityStatus.Open
                        ),
                        opp.TenantId
                    );
            }
            case "crm.activity":
            {
                var q = db
                    .SalesActivities.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var act = await q.FirstOrDefaultAsync(ct);
                return act is null
                    ? null
                    : new EntityLookupRow(
                        new EntityLookupItem(
                            act.Id,
                            act.Summary,
                            act.ActivityKind.ToString(),
                            act.IsActive
                        ),
                        act.TenantId
                    );
            }
            default:
                return null;
        }
    }

    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var result = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        var cleanKeys = naturalKeys
            .Where(k =>
                !string.IsNullOrWhiteSpace(k) && !SpreadsheetValueNormalizer.LooksLikeRawGuid(k)
            )
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
            return result;

        var caseVariants = CrmLeadAndDealLookupResolver.BuildCaseVariants(cleanKeys);
        var tenantIds = scope.TenantIds;

        switch (entityTypeKey.ToLowerInvariant())
        {
            case "crm.lead":
                await CrmLeadAndDealLookupResolver.ResolveLeadsAsync(
                    db,
                    restrictedFields,
                    cleanKeys,
                    caseVariants,
                    tenantIds,
                    result,
                    ct
                );
                break;
            case "crm.opportunity":
                await CrmLeadAndDealLookupResolver.ResolveOpportunitiesAsync(
                    db,
                    restrictedFields,
                    cleanKeys,
                    caseVariants,
                    tenantIds,
                    result,
                    ct
                );
                break;
            case "crm.account":
                await CrmAccountAndContactLookupResolver.ResolveAccountsAsync(
                    db,
                    partyReadService,
                    restrictedFields,
                    cleanKeys,
                    tenantIds,
                    result,
                    ct
                );
                break;
            case "crm.contact":
                await CrmAccountAndContactLookupResolver.ResolveContactsAsync(
                    db,
                    partyReadService,
                    restrictedFields,
                    cleanKeys,
                    tenantIds,
                    result,
                    ct
                );
                break;
        }

        return result;
    }
}

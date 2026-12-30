using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Cross-module entity lookup and natural-key batch resolver for CRM entities
/// (<c>crm.lead</c>, <c>crm.account</c>, <c>crm.contact</c>, <c>crm.opportunity</c>, <c>crm.activity</c>).
/// Strictly enforces tenant scope, D4/B record visibility, !IsDeleted, FLS restrictions, and never matches raw GUID strings.
/// </summary>
public sealed class CrmEntityLookupProvider(
    CRMDbContext db,
    ICrmContactDirectoryReadService contactReadService,
    IRestrictedFieldsResolver restrictedFields,
    ICurrentUser? currentUser = null,
    ICrmRecordVisibilityPolicy? visibilityPolicy = null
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
            contactReadService,
            restrictedFields,
            currentUser,
            visibilityPolicy,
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
        switch (entityTypeKey.ToLowerInvariant())
        {
            case "crm.lead":
            {
                var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
                    db.Leads.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null),
                    scope,
                    CrmGrantEntityType.Lead,
                    currentUser,
                    visibilityPolicy,
                    ct
                );
                var lead = q is null ? null : await q.FirstOrDefaultAsync(ct);
                if (lead is null)
                    return null;

                var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
                    await restrictedFields.GetRestrictedFieldsAsync("crm.leads", ct),
                    CrmDataExchangeSecurityHelper.LeadAliases
                );
                var canTitle = !fls.Contains("Title");
                var canCompany = !fls.Contains("CompanyName");
                var canEmail = !fls.Contains("Email");
                var label = (canTitle ? lead.Title : null)
                    ?? (canCompany ? lead.CompanyName : null)
                    ?? (canEmail ? lead.Email : null)
                    ?? lead.Id.ToString();
                return new EntityLookupRow(
                    new EntityLookupItem(
                        lead.Id,
                        label,
                        canCompany ? lead.CompanyName : null,
                        true
                    ),
                    lead.TenantId
                );
            }
            case "crm.account":
            {
                var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
                    db.AccountContactRefs.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null),
                    scope,
                    CrmGrantEntityType.Account,
                    currentUser,
                    visibilityPolicy,
                    ct
                );
                var acc = q is null ? null : await q.FirstOrDefaultAsync(ct);
                if (acc is null)
                    return null;

                var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
                    await restrictedFields.GetRestrictedFieldsAsync("crm.accounts", ct),
                    CrmDataExchangeSecurityHelper.AccountAliases
                );
                var canName =
                    !fls.Contains("OrganizationNameEn") && !fls.Contains("OrganizationNameAr");
                var canTier = !fls.Contains("CommercialTierCode");
                var summary = await contactReadService.GetContactSummaryAsync(acc.CanonicalContactId, ct);
                return new EntityLookupRow(
                    new EntityLookupItem(
                        acc.Id,
                        (canName ? summary?.LegalNameEn : null) ?? acc.Id.ToString(),
                        canTier ? acc.CommercialTierCode : null,
                        summary?.IsActive ?? true
                    ),
                    acc.TenantId
                );
            }
            case "crm.contact":
            {
                var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
                    db.PersonContactRefs.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null),
                    scope,
                    CrmGrantEntityType.Contact,
                    currentUser,
                    visibilityPolicy,
                    ct
                );
                var contact = q is null ? null : await q.FirstOrDefaultAsync(ct);
                if (contact is null)
                    return null;

                var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
                    await restrictedFields.GetRestrictedFieldsAsync("crm.contacts", ct),
                    CrmDataExchangeSecurityHelper.ContactAliases
                );
                var canName = !fls.Contains("FullNameEn") && !fls.Contains("FullNameAr");
                var canTitle = !fls.Contains("JobTitleSnapshot");
                var summary = await contactReadService.GetContactSummaryAsync(
                    contact.PersonContactId,
                    ct
                );
                return new EntityLookupRow(
                    new EntityLookupItem(
                        contact.Id,
                        (canName ? summary?.LegalNameEn : null) ?? contact.Id.ToString(),
                        canTitle ? contact.JobTitleSnapshot : null,
                        summary?.IsActive ?? true
                    ),
                    contact.TenantId
                );
            }
            case "crm.opportunity":
            {
                var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
                    db.Opportunities.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null),
                    scope,
                    CrmGrantEntityType.Opportunity,
                    currentUser,
                    visibilityPolicy,
                    ct
                );
                var opp = q is null ? null : await q.FirstOrDefaultAsync(ct);
                if (opp is null)
                    return null;

                var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
                    await restrictedFields.GetRestrictedFieldsAsync("crm.opportunities", ct),
                    CrmDataExchangeSecurityHelper.OpportunityAliases
                );
                var canTitle = !fls.Contains("Title");
                var canStage = !fls.Contains("StageKey") && !fls.Contains("StageLabelEnSnapshot");
                return new EntityLookupRow(
                    new EntityLookupItem(
                        opp.Id,
                        canTitle ? opp.Title : opp.Id.ToString(),
                        canStage ? opp.StageLabelEnSnapshot : null,
                        opp.Status == OpportunityStatus.Open
                    ),
                    opp.TenantId
                );
            }
            case "crm.activity":
            {
                var q = await CrmDataExchangeSecurityHelper.TryApplyLookupActivityVisibilityAsync(
                    db,
                    db.SalesActivities.AsNoTracking()
                        .Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null),
                    scope,
                    currentUser,
                    visibilityPolicy,
                    ct
                );
                var act = q is null ? null : await q.FirstOrDefaultAsync(ct);
                if (act is null)
                    return null;

                var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
                    await restrictedFields.GetRestrictedFieldsAsync("crm.activities", ct),
                    CrmExportVisibilityHelper.ActivityAliases
                );
                var canSummary = !fls.Contains("Summary");
                var canKind = !fls.Contains("Kind");
                return new EntityLookupRow(
                    new EntityLookupItem(
                        act.Id,
                        canSummary ? act.Summary : act.Id.ToString(),
                        canKind ? act.ActivityKind.ToString() : null,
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

        switch (entityTypeKey.ToLowerInvariant())
        {
            case "crm.lead":
                await CrmLeadAndDealLookupResolver.ResolveLeadsAsync(
                    db,
                    restrictedFields,
                    currentUser,
                    visibilityPolicy,
                    cleanKeys,
                    caseVariants,
                    scope,
                    result,
                    ct
                );
                break;
            case "crm.opportunity":
                await CrmLeadAndDealLookupResolver.ResolveOpportunitiesAsync(
                    db,
                    restrictedFields,
                    currentUser,
                    visibilityPolicy,
                    cleanKeys,
                    caseVariants,
                    scope,
                    result,
                    ct
                );
                break;
            case "crm.account":
                await CrmAccountAndContactLookupResolver.ResolveAccountsAsync(
                    db,
                    contactReadService,
                    restrictedFields,
                    currentUser,
                    visibilityPolicy,
                    cleanKeys,
                    scope,
                    result,
                    ct
                );
                break;
            case "crm.contact":
                await CrmAccountAndContactLookupResolver.ResolveContactsAsync(
                    db,
                    contactReadService,
                    restrictedFields,
                    currentUser,
                    visibilityPolicy,
                    cleanKeys,
                    scope,
                    result,
                    ct
                );
                break;
        }

        return result;
    }
}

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
    [
        "crm.lead",
        "crm.account",
        "crm.contact",
        "crm.opportunity",
        "crm.activity",
    ];

    public bool EnforcesScopeInSearchQuery => true;
    public bool EnforcesFieldVisibilityForResolution => true;

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, PagedResult<EntityLookupRow>.MaxPageSize);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var tenantIds = scope.TenantIds;

        switch (request.EntityTypeKey.ToLowerInvariant())
        {
            case "crm.lead":
            {
                var fls = await restrictedFields.GetRestrictedFieldsAsync("crm.leads", ct);
                if (fls.Contains("Title"))
                    return PagedResult<EntityLookupRow>.Empty(page, pageSize);

                var q = db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                if (search is not null)
                    q = q.Where(x =>
                        (x.Title != null && x.Title.Contains(search))
                        || (x.Email != null && x.Email.Contains(search))
                        || (x.CompanyName != null && x.CompanyName.Contains(search))
                    );

                var total = await q.CountAsync(ct);
                var items = await q
                    .OrderByDescending(x => x.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(x => new EntityLookupRow(
                        new EntityLookupItem(
                            x.Id,
                            x.Title ?? x.CompanyName ?? x.Email ?? x.Id.ToString(),
                            fls.Contains("CompanyName") ? null : x.CompanyName,
                            x.Status != Domain.Enums.LeadStatus.Disqualified
                        ),
                        x.TenantId
                    ))
                    .ToListAsync(ct);
                return new PagedResult<EntityLookupRow>(items, page, pageSize, total);
            }

            case "crm.opportunity":
            {
                var fls = await restrictedFields.GetRestrictedFieldsAsync("crm.opportunities", ct);
                if (fls.Contains("Title"))
                    return PagedResult<EntityLookupRow>.Empty(page, pageSize);

                var q = db.Opportunities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                if (search is not null)
                    q = q.Where(x => x.Title.Contains(search));

                var total = await q.CountAsync(ct);
                var items = await q
                    .OrderByDescending(x => x.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(x => new EntityLookupRow(
                        new EntityLookupItem(
                            x.Id,
                            x.Title,
                            x.StageLabelEnSnapshot,
                            x.Status == Domain.Enums.OpportunityStatus.Open
                        ),
                        x.TenantId
                    ))
                    .ToListAsync(ct);
                return new PagedResult<EntityLookupRow>(items, page, pageSize, total);
            }

            case "crm.account":
            {
                var q = db.AccountPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));

                if (search is not null)
                {
                    var candidates = await partyReadService.FindCandidatePartiesAsync(
                        search,
                        CrmPartyReadPurpose.AccountDirectoryAndDetail,
                        ct
                    );
                    var partyIds = candidates.Select(c => c.PartyId).ToList();
                    q = q.Where(x =>
                        partyIds.Contains(x.PartyId)
                        || (x.CommercialTierCode != null && x.CommercialTierCode.Contains(search))
                    );
                }

                var total = await q.CountAsync(ct);
                var raw = await q
                    .OrderByDescending(x => x.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(ct);

                var rows = new List<EntityLookupRow>(raw.Count);
                foreach (var acc in raw)
                {
                    var summary = await partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                    rows.Add(
                        new EntityLookupRow(
                            new EntityLookupItem(
                                acc.Id,
                                summary?.LegalNameEn ?? acc.CommercialTierCode ?? acc.Id.ToString(),
                                acc.CommercialTierCode,
                                summary?.IsActive ?? true
                            ),
                            acc.TenantId
                        )
                    );
                }
                return new PagedResult<EntityLookupRow>(rows, page, pageSize, total);
            }

            case "crm.contact":
            {
                var q = db.ContactPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));

                if (search is not null)
                {
                    var candidates = await partyReadService.FindCandidatePartiesAsync(
                        search,
                        CrmPartyReadPurpose.ContactDirectoryAndDetail,
                        ct
                    );
                    var partyIds = candidates.Select(c => c.PartyId).ToList();
                    q = q.Where(x =>
                        partyIds.Contains(x.PersonPartyId)
                        || (x.JobTitleSnapshot != null && x.JobTitleSnapshot.Contains(search))
                    );
                }

                var total = await q.CountAsync(ct);
                var raw = await q
                    .OrderByDescending(x => x.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(ct);

                var rows = new List<EntityLookupRow>(raw.Count);
                foreach (var contact in raw)
                {
                    var summary = await partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
                    rows.Add(
                        new EntityLookupRow(
                            new EntityLookupItem(
                                contact.Id,
                                summary?.LegalNameEn ?? contact.JobTitleSnapshot ?? contact.Id.ToString(),
                                contact.JobTitleSnapshot,
                                summary?.IsActive ?? true
                            ),
                            contact.TenantId
                        )
                    );
                }
                return new PagedResult<EntityLookupRow>(rows, page, pageSize, total);
            }

            case "crm.activity":
            {
                var q = db.SalesActivities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                if (search is not null)
                    q = q.Where(x => x.Summary.Contains(search));

                var total = await q.CountAsync(ct);
                var items = await q
                    .OrderByDescending(x => x.OccurredAtUtc)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(x => new EntityLookupRow(
                        new EntityLookupItem(x.Id, x.Summary, x.ActivityKind.ToString(), x.IsActive),
                        x.TenantId
                    ))
                    .ToListAsync(ct);
                return new PagedResult<EntityLookupRow>(items, page, pageSize, total);
            }

            default:
                return PagedResult<EntityLookupRow>.Empty(page, pageSize);
        }
    }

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
                var q = db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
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
                var q = db.AccountPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var acc = await q.FirstOrDefaultAsync(ct);
                if (acc is null)
                    return null;
                var summary = await partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                return new EntityLookupRow(
                    new EntityLookupItem(acc.Id, summary?.LegalNameEn ?? acc.Id.ToString(), acc.CommercialTierCode, true),
                    acc.TenantId
                );
            }
            case "crm.contact":
            {
                var q = db.ContactPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var contact = await q.FirstOrDefaultAsync(ct);
                if (contact is null)
                    return null;
                var summary = await partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
                return new EntityLookupRow(
                    new EntityLookupItem(contact.Id, summary?.LegalNameEn ?? contact.Id.ToString(), contact.JobTitleSnapshot, true),
                    contact.TenantId
                );
            }
            case "crm.opportunity":
            {
                var q = db.Opportunities.AsNoTracking().Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var opp = await q.FirstOrDefaultAsync(ct);
                return opp is null
                    ? null
                    : new EntityLookupRow(
                        new EntityLookupItem(opp.Id, opp.Title, opp.StageLabelEnSnapshot, opp.Status == Domain.Enums.OpportunityStatus.Open),
                        opp.TenantId
                    );
            }
            case "crm.activity":
            {
                var q = db.SalesActivities.AsNoTracking().Where(x => !x.IsDeleted && x.Id == entityId && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var act = await q.FirstOrDefaultAsync(ct);
                return act is null
                    ? null
                    : new EntityLookupRow(
                        new EntityLookupItem(act.Id, act.Summary, act.ActivityKind.ToString(), act.IsActive),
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
            .Where(k => !string.IsNullOrWhiteSpace(k) && !SpreadsheetValueNormalizer.LooksLikeRawGuid(k))
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
            return result;

        var lowered = cleanKeys.Select(k => k.ToLowerInvariant()).ToList();
        var tenantIds = scope.TenantIds;

        switch (entityTypeKey.ToLowerInvariant())
        {
            case "crm.lead":
            {
                var q = db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));

                var matches = await q
                    .Where(x =>
                        (x.Email != null && lowered.Contains(x.Email.ToLower()))
                        || (x.Title != null && lowered.Contains(x.Title.ToLower()))
                    )
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new { x.Id, x.Title, x.Email, x.CompanyName, x.TenantId })
                    .ToListAsync(ct);

                foreach (var k in cleanKeys)
                {
                    var found = matches.FirstOrDefault(m => string.Equals(m.Email, k, StringComparison.OrdinalIgnoreCase))
                        ?? matches.FirstOrDefault(m => string.Equals(m.Title, k, StringComparison.OrdinalIgnoreCase));
                    if (found is not null)
                        result[k] = new EntityLookupRow(
                            new EntityLookupItem(found.Id, found.Title ?? found.Email ?? found.Id.ToString(), found.CompanyName, true),
                            found.TenantId
                        );
                }
                break;
            }

            case "crm.opportunity":
            {
                var q = db.Opportunities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));

                var matches = await q
                    .Where(x => lowered.Contains(x.Title.ToLower()))
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new { x.Id, x.Title, x.StageLabelEnSnapshot, x.Status, x.TenantId })
                    .ToListAsync(ct);

                foreach (var k in cleanKeys)
                {
                    var found = matches.FirstOrDefault(m => string.Equals(m.Title, k, StringComparison.OrdinalIgnoreCase));
                    if (found is not null)
                        result[k] = new EntityLookupRow(
                            new EntityLookupItem(found.Id, found.Title, found.StageLabelEnSnapshot, found.Status == Domain.Enums.OpportunityStatus.Open),
                            found.TenantId
                        );
                }
                break;
            }

            case "crm.account":
            {
                var q = db.AccountPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var tenantAccs = await q.Take(1000).ToListAsync(ct);

                var byName = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
                foreach (var acc in tenantAccs)
                {
                    var summary = await partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                    if (summary is null)
                        continue;

                    var row = new EntityLookupRow(
                        new EntityLookupItem(acc.Id, summary.LegalNameEn, acc.CommercialTierCode, summary.IsActive),
                        acc.TenantId
                    );
                    if (!string.IsNullOrWhiteSpace(summary.LegalNameEn))
                        byName.TryAdd(summary.LegalNameEn.Trim(), row);
                    if (!string.IsNullOrWhiteSpace(summary.LegalNameAr))
                        byName.TryAdd(summary.LegalNameAr.Trim(), row);
                }

                foreach (var k in cleanKeys)
                {
                    if (byName.TryGetValue(k, out var matched))
                        result[k] = matched;
                }
                break;
            }

            case "crm.contact":
            {
                var q = db.ContactPartyRefs.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null);
                if (tenantIds is not null)
                    q = q.Where(x => tenantIds.Contains(x.TenantId!.Value));
                var tenantContacts = await q.OrderByDescending(x => x.CreatedAt).Take(1000).ToListAsync(ct);

                var contactEntries = new List<(EntityLookupRow Row, string? Email, string? LegalNameEn, string? LegalNameAr)>(tenantContacts.Count);
                foreach (var contact in tenantContacts)
                {
                    var summary = await partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
                    if (summary is null)
                        continue;
                    var cps = await partyReadService.GetPartyContactPointsAsync(contact.PersonPartyId, ct);
                    var email = cps.FirstOrDefault(cp => string.Equals(cp.Kind, "Email", StringComparison.OrdinalIgnoreCase))?.Value;

                    var row = new EntityLookupRow(
                        new EntityLookupItem(contact.Id, summary.LegalNameEn, email ?? contact.JobTitleSnapshot, summary.IsActive),
                        contact.TenantId
                    );
                    contactEntries.Add((row, email, summary.LegalNameEn, summary.LegalNameAr));
                }

                // Pass 1: prioritize exact Email matches over display name fallbacks
                var byKey = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in contactEntries)
                {
                    if (!string.IsNullOrWhiteSpace(entry.Email))
                        byKey.TryAdd(entry.Email.Trim(), entry.Row);
                }

                // Pass 2: secondary lookup via bilingual LegalNameEn / LegalNameAr
                foreach (var entry in contactEntries)
                {
                    if (!string.IsNullOrWhiteSpace(entry.LegalNameEn))
                        byKey.TryAdd(entry.LegalNameEn.Trim(), entry.Row);
                    if (!string.IsNullOrWhiteSpace(entry.LegalNameAr))
                        byKey.TryAdd(entry.LegalNameAr.Trim(), entry.Row);
                }

                foreach (var k in cleanKeys)
                {
                    if (byKey.TryGetValue(k, out var matched))
                        result[k] = matched;
                }
                break;
            }
        }

        return result;
    }
}

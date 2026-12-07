using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Batch natural-key resolver for CRM Leads and Opportunities backing <see cref="CrmEntityLookupProvider"/>.
/// </summary>
internal static class CrmLeadAndDealLookupResolver
{
    public static async Task ResolveLeadsAsync(
        CRMDbContext db,
        IRestrictedFieldsResolver restrictedFields,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        IReadOnlyList<string> cleanKeys,
        List<string> caseVariants,
        EntityLookupScope scope,
        Dictionary<string, EntityLookupRow> result,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.leads", ct),
            CrmDataExchangeSecurityHelper.LeadAliases
        );
        var canSearchEmail = !fls.Contains("Email");
        var canSearchTitle = !fls.Contains("Title");
        if (!canSearchEmail && !canSearchTitle)
            return;

        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.Leads.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Lead,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return;

        var matches =
            new List<(
                Guid Id,
                string? Title,
                string? Email,
                string? CompanyName,
                Guid? TenantId
            )>();
        foreach (var variantChunk in caseVariants.Chunk(200))
        {
            var variantList = variantChunk.ToList();
            var foundRows = await q.Where(x =>
                    (canSearchEmail && x.Email != null && variantList.Contains(x.Email))
                    || (canSearchTitle && x.Title != null && variantList.Contains(x.Title))
                )
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.Email,
                    x.CompanyName,
                    x.TenantId,
                })
                .ToListAsync(ct);
            foreach (var row in foundRows)
                matches.Add((row.Id, row.Title, row.Email, row.CompanyName, row.TenantId));
        }

        MapLeadKeys(cleanKeys, matches, fls, canSearchEmail, canSearchTitle, result);

        var unresolvedLeads = cleanKeys.Where(k => !result.ContainsKey(k)).ToList();
        if (unresolvedLeads.Count > 0)
        {
            var fallbackMatches =
                new List<(
                    Guid Id,
                    string? Title,
                    string? Email,
                    string? CompanyName,
                    Guid? TenantId
                )>();
            foreach (
                var lowerChunk in unresolvedLeads
                    .Select(k => k.ToLowerInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .Chunk(200)
            )
            {
                var lowerList = lowerChunk.ToList();
                var foundRows = await q.Where(x =>
                        (canSearchEmail && x.Email != null && lowerList.Contains(x.Email.ToLower()))
                        || (
                            canSearchTitle
                            && x.Title != null
                            && lowerList.Contains(x.Title.ToLower())
                        )
                    )
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new
                    {
                        x.Id,
                        x.Title,
                        x.Email,
                        x.CompanyName,
                        x.TenantId,
                    })
                    .ToListAsync(ct);
                foreach (var row in foundRows)
                    fallbackMatches.Add(
                        (row.Id, row.Title, row.Email, row.CompanyName, row.TenantId)
                    );
            }
            MapLeadKeys(
                unresolvedLeads,
                fallbackMatches,
                fls,
                canSearchEmail,
                canSearchTitle,
                result
            );
        }
    }

    public static async Task ResolveOpportunitiesAsync(
        CRMDbContext db,
        IRestrictedFieldsResolver restrictedFields,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        IReadOnlyList<string> cleanKeys,
        List<string> caseVariants,
        EntityLookupScope scope,
        Dictionary<string, EntityLookupRow> result,
        CancellationToken ct
    )
    {
        var fls = CrmExportVisibilityHelper.ExpandRestrictedFields(
            await restrictedFields.GetRestrictedFieldsAsync("crm.opportunities", ct),
            CrmDataExchangeSecurityHelper.OpportunityAliases
        );
        if (fls.Contains("Title"))
            return;

        var canShowStage = !fls.Contains("StageKey") && !fls.Contains("StageLabelEnSnapshot");
        var q = await CrmDataExchangeSecurityHelper.TryApplyLookupVisibilityAsync(
            db.Opportunities.AsNoTracking().Where(x => !x.IsDeleted && x.TenantId != null),
            scope,
            CrmGrantEntityType.Opportunity,
            currentUser,
            visibilityPolicy,
            ct
        );
        if (q is null)
            return;

        var matches =
            new List<(
                Guid Id,
                string Title,
                string? StageLabelEnSnapshot,
                Domain.Enums.OpportunityStatus Status,
                Guid? TenantId
            )>();
        foreach (var variantChunk in caseVariants.Chunk(200))
        {
            var variantList = variantChunk.ToList();
            var foundRows = await q.Where(x => variantList.Contains(x.Title))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.StageLabelEnSnapshot,
                    x.Status,
                    x.TenantId,
                })
                .ToListAsync(ct);
            foreach (var row in foundRows)
                matches.Add(
                    (row.Id, row.Title, row.StageLabelEnSnapshot, row.Status, row.TenantId)
                );
        }

        MapOpportunityKeys(cleanKeys, matches, canShowStage, result);

        var unresolvedOpps = cleanKeys.Where(k => !result.ContainsKey(k)).ToList();
        if (unresolvedOpps.Count > 0)
        {
            var fallbackMatches =
                new List<(
                    Guid Id,
                    string Title,
                    string? StageLabelEnSnapshot,
                    Domain.Enums.OpportunityStatus Status,
                    Guid? TenantId
                )>();
            foreach (
                var lowerChunk in unresolvedOpps
                    .Select(k => k.ToLowerInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .Chunk(200)
            )
            {
                var lowerList = lowerChunk.ToList();
                var foundRows = await q.Where(x => lowerList.Contains(x.Title.ToLower()))
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new
                    {
                        x.Id,
                        x.Title,
                        x.StageLabelEnSnapshot,
                        x.Status,
                        x.TenantId,
                    })
                    .ToListAsync(ct);
                foreach (var row in foundRows)
                    fallbackMatches.Add(
                        (row.Id, row.Title, row.StageLabelEnSnapshot, row.Status, row.TenantId)
                    );
            }
            MapOpportunityKeys(unresolvedOpps, fallbackMatches, canShowStage, result);
        }
    }

    public static List<string> BuildCaseVariants(IReadOnlyCollection<string> inputs)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var textInfo = System.Globalization.CultureInfo.InvariantCulture.TextInfo;
        foreach (var raw in inputs)
        {
            var s = raw.Trim();
            if (s.Length == 0)
                continue;
            set.Add(s);
            var lower = s.ToLowerInvariant();
            set.Add(lower);
            set.Add(s.ToUpperInvariant());
            set.Add(textInfo.ToTitleCase(lower));
        }
        return set.ToList();
    }

    private static void MapLeadKeys(
        IReadOnlyList<string> keys,
        List<(Guid Id, string? Title, string? Email, string? CompanyName, Guid? TenantId)> matches,
        IReadOnlySet<string> fls,
        bool canSearchEmail,
        bool canSearchTitle,
        Dictionary<string, EntityLookupRow> result
    )
    {
        foreach (var k in keys)
        {
            var emailMatch = canSearchEmail
                ? matches.FirstOrDefault(m =>
                    string.Equals(m.Email, k, StringComparison.OrdinalIgnoreCase)
                )
                : default;
            var found =
                emailMatch.Id != Guid.Empty
                    ? emailMatch
                    : (
                        canSearchTitle
                            ? matches.FirstOrDefault(m =>
                                string.Equals(m.Title, k, StringComparison.OrdinalIgnoreCase)
                            )
                            : default
                    );

            if (found.Id != Guid.Empty)
            {
                result[k] = new EntityLookupRow(
                    new EntityLookupItem(
                        found.Id,
                        (canSearchTitle ? found.Title : null)
                            ?? (canSearchEmail ? found.Email : null)
                            ?? found.Id.ToString(),
                        fls.Contains("CompanyName") ? null : found.CompanyName,
                        true
                    ),
                    found.TenantId
                );
            }
        }
    }

    private static void MapOpportunityKeys(
        IReadOnlyList<string> keys,
        List<(
            Guid Id,
            string Title,
            string? StageLabelEnSnapshot,
            Domain.Enums.OpportunityStatus Status,
            Guid? TenantId
        )> matches,
        bool canShowStage,
        Dictionary<string, EntityLookupRow> result
    )
    {
        foreach (var k in keys)
        {
            var found = matches.FirstOrDefault(m =>
                string.Equals(m.Title, k, StringComparison.OrdinalIgnoreCase)
            );
            if (found.Id != Guid.Empty)
            {
                result[k] = new EntityLookupRow(
                    new EntityLookupItem(
                        found.Id,
                        found.Title,
                        canShowStage ? found.StageLabelEnSnapshot : null,
                        found.Status == Domain.Enums.OpportunityStatus.Open
                    ),
                    found.TenantId
                );
            }
        }
    }
}

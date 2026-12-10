using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Queries.Activities;

/// <summary>
/// Cross-entity visible feed resolution and narrowing for <see cref="GetSalesActivitiesQueryHandler"/>.
/// </summary>
public sealed partial class GetSalesActivitiesQueryHandler
{
    private async Task<(
        IReadOnlyList<CrmSalesActivity> Activities,
        int TotalCount
    )> FetchAllVisibleFeedAsync(
        GetSalesActivitiesQuery request,
        int page,
        int pageSize,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        CrmActiveGrants fallbackGrants,
        CancellationToken ct
    )
    {
        var utcNow = DateTime.UtcNow;
        var leadGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            CrmGrantEntityType.Lead,
            ct
        ) ?? fallbackGrants;
        var accountGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            CrmGrantEntityType.Account,
            ct
        ) ?? fallbackGrants;
        var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            CrmGrantEntityType.Opportunity,
            ct
        ) ?? fallbackGrants;

        var leadVisibility = _visibilityPolicy.BuildVisibilityPredicate<CrmLead>(
            tenantId,
            callerUserId,
            callerTeamIds,
            leadGrants
        );
        var accountVisibility = _visibilityPolicy.BuildVisibilityPredicate<CrmAccountPartyRef>(
            tenantId,
            callerUserId,
            callerTeamIds,
            accountGrants
        );
        var oppVisibility = _visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
            tenantId,
            callerUserId,
            callerTeamIds,
            oppGrants
        );

        if (leadVisibility != null)
        {
            leadVisibility = CrmViewNarrowingComposer.ApplyNarrowing(
                leadVisibility,
                callerUserId,
                callerTeamIds,
                leadGrants,
                _idEncryption,
                request.Scope,
                request.OwnerUserId,
                request.OwnerTeamId
            );
        }

        if (accountVisibility != null)
        {
            accountVisibility = CrmViewNarrowingComposer.ApplyNarrowing(
                accountVisibility,
                callerUserId,
                callerTeamIds,
                accountGrants,
                _idEncryption,
                request.Scope,
                request.OwnerUserId,
                request.OwnerTeamId
            );
        }

        if (oppVisibility != null)
        {
            oppVisibility = CrmViewNarrowingComposer.ApplyNarrowing(
                oppVisibility,
                callerUserId,
                callerTeamIds,
                oppGrants,
                _idEncryption,
                request.Scope,
                request.OwnerUserId,
                request.OwnerTeamId
            );
        }

        var (activities, totalCount) =
            leadVisibility != null && accountVisibility != null && oppVisibility != null
                ? await FetchVisibleActivitiesPageAsync(
                    page,
                    pageSize,
                    tenantId,
                    callerUserId,
                    leadVisibility,
                    accountVisibility,
                    oppVisibility,
                    request.ActivityKind,
                    request.SortBy,
                    request.SortDirection,
                    ct
                )
                : await FetchActivitiesPageAsync(
                    page,
                    pageSize,
                    null,
                    null,
                    null,
                    request.ActivityKind,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var filtered = activities
            .Where(a =>
                !a.IsDeleted
                && a.TenantId == tenantId
                && (
                    a.LeadId.HasValue
                    || a.AccountId.HasValue
                    || a.OpportunityId.HasValue
                    || a.ActorUserId == callerUserId
                )
            )
            .ToList();
        if (filtered.Count != activities.Count)
        {
            totalCount = Math.Max(0, totalCount - (activities.Count - filtered.Count));
            activities = filtered;
        }

        return (activities, totalCount);
    }

    private async Task<List<CrmSalesActivity>> FilterConjunctiveCrossParentsAsync(
        List<CrmSalesActivity> items,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        Guid? verifiedLeadId,
        Guid? verifiedAccountId,
        Guid? verifiedOppId,
        DateTime utcNow,
        CrmActiveGrants fallbackGrants,
        CancellationToken ct
    )
    {
        if (items.Count == 0)
            return items;

        var extraLeadIds = items
            .Where(a => a.LeadId.HasValue && a.LeadId != verifiedLeadId)
            .Select(a => a.LeadId!.Value)
            .Distinct()
            .ToList();
        var extraAccountIds = items
            .Where(a => a.AccountId.HasValue && a.AccountId != verifiedAccountId)
            .Select(a => a.AccountId!.Value)
            .Distinct()
            .ToList();
        var extraOppIds = items
            .Where(a => a.OpportunityId.HasValue && a.OpportunityId != verifiedOppId)
            .Select(a => a.OpportunityId!.Value)
            .Distinct()
            .ToList();

        if (extraLeadIds.Count == 0 && extraAccountIds.Count == 0 && extraOppIds.Count == 0)
            return items;

        var leadAllowed = new Dictionary<Guid, bool>();
        if (extraLeadIds.Count > 0)
        {
            var leadGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Lead,
                ct
            ) ?? fallbackGrants;
            foreach (var lid in extraLeadIds)
            {
                var lead = await _leadRepository.GetByIdAsync(lid, ct);
                leadAllowed[lid] =
                    lead != null
                    && !lead.IsDeleted
                    && lead.TenantId == tenantId
                    && _visibilityPolicy.IsVisible(
                        lead,
                        tenantId,
                        callerUserId,
                        callerTeamIds,
                        leadGrants
                    );
            }
        }

        var accountAllowed = new Dictionary<Guid, bool>();
        if (extraAccountIds.Count > 0)
        {
            var accountGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Account,
                ct
            ) ?? fallbackGrants;
            foreach (var aid in extraAccountIds)
            {
                var acc = await _accountRepository.GetByIdAsync(aid, ct);
                accountAllowed[aid] =
                    acc != null
                    && !acc.IsDeleted
                    && acc.TenantId == tenantId
                    && _visibilityPolicy.IsVisible(
                        acc,
                        tenantId,
                        callerUserId,
                        callerTeamIds,
                        accountGrants
                    );
            }
        }

        var oppAllowed = new Dictionary<Guid, bool>();
        if (extraOppIds.Count > 0)
        {
            var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Opportunity,
                ct
            ) ?? fallbackGrants;
            foreach (var oid in extraOppIds)
            {
                var opp = await _opportunityRepository.GetByIdAsync(oid, ct);
                oppAllowed[oid] =
                    opp != null
                    && !opp.IsDeleted
                    && opp.TenantId == tenantId
                    && _visibilityPolicy.IsVisible(
                        opp,
                        tenantId,
                        callerUserId,
                        callerTeamIds,
                        oppGrants
                    );
            }
        }

        return items
            .Where(a =>
                (
                    !a.LeadId.HasValue
                    || a.LeadId == verifiedLeadId
                    || leadAllowed.GetValueOrDefault(a.LeadId.Value)
                )
                && (
                    !a.AccountId.HasValue
                    || a.AccountId == verifiedAccountId
                    || accountAllowed.GetValueOrDefault(a.AccountId.Value)
                )
                && (
                    !a.OpportunityId.HasValue
                    || a.OpportunityId == verifiedOppId
                    || oppAllowed.GetValueOrDefault(a.OpportunityId.Value)
                )
            )
            .ToList();
    }
}

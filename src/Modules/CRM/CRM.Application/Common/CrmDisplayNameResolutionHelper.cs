using System.Linq.Expressions;
using System.Text.Json;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Batch display-name hydrator for CRM Leads, Opportunities, Accounts, Contacts, and Buying Committee roles.
/// Resolves PartyKernel legal names, account refs, contacts, and tenant user/team owner names with zero N+1 queries.
/// </summary>
public static class CrmDisplayNameResolutionHelper
{
    public static async Task<
        IReadOnlyDictionary<Guid, CrmRecordDisplayNames>
    > ResolveForOpportunitiesAsync(
        Guid tenantId,
        IReadOnlyCollection<CrmOpportunity> opportunities,
        ICrmContactDirectoryReadService? partyReadService,
        ICrmAccountPartyRefRepository? accountRepository,
        ICrmOpportunityRepository? opportunityRepository,
        ICrmTenantUserLookupReader? userLookupReader,
        ICrmTenantTeamLookupReader? teamLookupReader,
        CancellationToken ct
    )
    {
        var results = new Dictionary<Guid, CrmRecordDisplayNames>(opportunities.Count);
        if (opportunities.Count == 0)
            return results;

        var oppIds = opportunities
            .Select(o => o.Id)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var accountIds = opportunities
            .Where(o => o.AccountId.HasValue && o.AccountId.Value != Guid.Empty)
            .Select(o => o.AccountId!.Value)
            .Distinct()
            .ToList();

        var accountsById =
            accountRepository != null && accountIds.Count > 0
                ? await accountRepository.GetByIdsAsync(accountIds, ct)
                : new Dictionary<Guid, CrmAccountPartyRef>();

        var contactRoles =
            opportunityRepository != null && oppIds.Count > 0
                ? await opportunityRepository.GetContactRolesByOpportunityIdsAsync(oppIds, ct)
                : Array.Empty<CrmDealContactRole>();

        var primaryRoleByOpp = contactRoles
            .GroupBy(r => r.OpportunityId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.IsPrimary).ThenBy(r => r.CreatedAt).First()
            );

        var partyIds = new HashSet<Guid>();
        foreach (var opp in opportunities)
            if (opp.PartyId.HasValue && opp.PartyId.Value != Guid.Empty)
                partyIds.Add(opp.PartyId.Value);
        foreach (var acc in accountsById.Values)
            if (acc.TenantId == tenantId && acc.PartyId != Guid.Empty)
                partyIds.Add(acc.PartyId);
        foreach (var role in primaryRoleByOpp.Values)
            if (role.TenantId == tenantId && role.ContactPartyId != Guid.Empty)
                partyIds.Add(role.ContactPartyId);

        var partySummaries = await BatchResolvePartiesAsync(partyReadService, partyIds, ct);

        var ownerUserIds = opportunities
            .Where(o => o.OwnerUserId.HasValue && o.OwnerUserId.Value != Guid.Empty)
            .Select(o => o.OwnerUserId!.Value)
            .Distinct()
            .ToList();
        var ownerTeamIds = opportunities
            .Where(o => o.OwnerTeamId.HasValue && o.OwnerTeamId.Value != Guid.Empty)
            .Select(o => o.OwnerTeamId!.Value)
            .Distinct()
            .ToList();

        var userNames =
            userLookupReader != null && ownerUserIds.Count > 0
                ? await userLookupReader.GetUserDisplayNamesAsync(tenantId, ownerUserIds, ct)
                : new Dictionary<Guid, string>();
        var teamNames =
            teamLookupReader != null && ownerTeamIds.Count > 0
                ? await teamLookupReader.GetTeamDisplayNamesAsync(tenantId, ownerTeamIds, ct)
                : new Dictionary<Guid, string>();

        foreach (var opp in opportunities)
        {
            string? partyName = null,
                accountName = null,
                primaryContactName = null;
            if (
                opp.PartyId.HasValue
                && partySummaries.TryGetValue(opp.PartyId.Value, out var partySummary)
                && !string.IsNullOrWhiteSpace(partySummary.LegalNameEn)
            )
            {
                partyName = partySummary.LegalNameEn;
                if (
                    string.Equals(
                        partySummary.ContactKind,
                        "Organization",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    accountName = partySummary.LegalNameEn;
                else if (
                    string.Equals(
                        partySummary.ContactKind,
                        "Person",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    primaryContactName = partySummary.LegalNameEn;
            }

            if (
                opp.AccountId.HasValue
                && accountsById.TryGetValue(opp.AccountId.Value, out var accountRef)
                && accountRef.TenantId == tenantId
                && partySummaries.TryGetValue(accountRef.PartyId, out var accSummary)
                && !string.IsNullOrWhiteSpace(accSummary.LegalNameEn)
            )
            {
                accountName = accSummary.LegalNameEn;
                partyName ??= accSummary.LegalNameEn;
            }

            if (
                primaryRoleByOpp.TryGetValue(opp.Id, out var primaryRole)
                && partySummaries.TryGetValue(primaryRole.ContactPartyId, out var contactSummary)
                && !string.IsNullOrWhiteSpace(contactSummary.LegalNameEn)
            )
            {
                primaryContactName = contactSummary.LegalNameEn;
                partyName ??= contactSummary.LegalNameEn;
            }

            string? ownerName = null;
            if (
                opp.OwnerUserId.HasValue
                && userNames.TryGetValue(opp.OwnerUserId.Value, out var resolvedUser)
            )
                ownerName = resolvedUser;
            else if (
                opp.OwnerTeamId.HasValue
                && teamNames.TryGetValue(opp.OwnerTeamId.Value, out var resolvedTeam)
            )
                ownerName = resolvedTeam;

            results[opp.Id] = new CrmRecordDisplayNames(
                partyName,
                accountName,
                primaryContactName,
                ownerName
            );
        }

        return results;
    }

    public static Task<IReadOnlyDictionary<Guid, CrmRecordDisplayNames>> ResolveForLeadsAsync(
        Guid tenantId,
        IReadOnlyCollection<CrmLead> leads,
        ICrmContactDirectoryReadService? partyReadService,
        ICrmAccountPartyRefRepository? accountRepository,
        ICrmTenantUserLookupReader? userLookupReader,
        ICrmTenantTeamLookupReader? teamLookupReader,
        CancellationToken ct
    ) =>
        CrmLeadAndAccountDisplayNameResolver.ResolveForLeadsAsync(
            tenantId,
            leads,
            partyReadService,
            accountRepository,
            userLookupReader,
            teamLookupReader,
            ct
        );

    public static async Task<
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>
    > BatchResolvePartiesAsync(
        ICrmContactDirectoryReadService? partyReadService,
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken ct
    )
    {
        if (partyReadService == null || partyIds.Count == 0)
            return new Dictionary<Guid, CrmContactMaskedSummaryDto>();

        var distinct = partyIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
            return new Dictionary<Guid, CrmContactMaskedSummaryDto>();

        var batch = await partyReadService.GetContactSummariesAsync(distinct, ct);
        if (batch is { Count: > 0 })
            return batch;

        var dict = new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        foreach (var id in distinct)
        {
            var item = await partyReadService.GetContactSummaryAsync(id, ct);
            if (item != null)
                dict[id] = item;
        }
        return dict;
    }

    public static (
        decimal? DiscountPercent,
        string? NextStepSummary
    ) ExtractOpportunityChecklistFields(string? exitChecklistJson)
    {
        if (string.IsNullOrWhiteSpace(exitChecklistJson))
            return (null, null);

        try
        {
            using var doc = JsonDocument.Parse(exitChecklistJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return (null, null);

            decimal? discount = null;
            if (
                doc.RootElement.TryGetProperty("discountPercent", out var discountEl)
                && discountEl.ValueKind == JsonValueKind.Number
                && discountEl.TryGetDecimal(out var parsedDiscount)
            )
                discount = parsedDiscount;

            string? nextStep = null;
            if (
                doc.RootElement.TryGetProperty("nextStepSummary", out var nextEl)
                && nextEl.ValueKind == JsonValueKind.String
            )
                nextStep = nextEl.GetString();

            return (discount, nextStep);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    public static async Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>>
    > BatchResolveContactPointsAsync(
        ICrmContactDirectoryReadService? partyReadService,
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken ct
    )
    {
        if (partyReadService == null || partyIds.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();

        var distinct = partyIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();

        var batch = await partyReadService.GetContactPointsBatchAsync(distinct, ct);
        if (batch is { Count: > 0 })
            return batch;

        var dict = new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();
        foreach (var id in distinct)
            dict[id] = await partyReadService.GetContactPointsAsync(id, ct);
        return dict;
    }

    public static Expression<Func<T, bool>> CombineAnd<T>(
        Expression<Func<T, bool>> first,
        Expression<Func<T, bool>>? second
    ) => CombineBinary(first, second, Expression.AndAlso);

    public static Expression<Func<T, bool>> CombineOr<T>(
        Expression<Func<T, bool>> first,
        Expression<Func<T, bool>>? second
    ) => CombineBinary(first, second, Expression.OrElse);

    private static Expression<Func<T, bool>> CombineBinary<T>(
        Expression<Func<T, bool>> first,
        Expression<Func<T, bool>>? second,
        Func<Expression, Expression, BinaryExpression> combiner
    )
    {
        if (second == null)
            return first;
        var param = Expression.Parameter(typeof(T), first.Parameters[0].Name ?? "x");
        var left = new ParameterReplaceVisitor(first.Parameters[0], param).Visit(first.Body);
        var right = new ParameterReplaceVisitor(second.Parameters[0], param).Visit(second.Body);
        return Expression.Lambda<Func<T, bool>>(combiner(left, right), param);
    }

    private sealed class ParameterReplaceVisitor : ExpressionVisitor
    {
        private readonly ParameterExpression _source;
        private readonly ParameterExpression _target;

        public ParameterReplaceVisitor(ParameterExpression source, ParameterExpression target)
        {
            _source = source;
            _target = target;
        }

        protected override Expression VisitParameter(ParameterExpression node) =>
            node == _source ? _target : base.VisitParameter(node);
    }
}

using System.Linq.Expressions;
using System.Text.Json;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Batch display-name hydrator for CRM Leads, Opportunities, Accounts, Contacts, and Buying Committee roles.
/// Resolves Contacts legal names, account refs, contacts, and tenant user/team owner names with zero N+1 queries.
/// </summary>
public static class CrmDisplayNameResolutionHelper
{
    public static async Task<
        IReadOnlyDictionary<Guid, CrmRecordDisplayNames>
    > ResolveForOpportunitiesAsync(
        Guid tenantId,
        IReadOnlyCollection<CrmOpportunity> opportunities,
        ICrmContactDirectoryReadService? contactReadService,
        ICrmAccountContactRefRepository? accountRepository,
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
                : new Dictionary<Guid, CrmAccountContactRef>();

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

        var canonicalContactIds = new HashSet<Guid>();
        foreach (var opp in opportunities)
            if (opp.CanonicalContactId.HasValue && opp.CanonicalContactId.Value != Guid.Empty)
                canonicalContactIds.Add(opp.CanonicalContactId.Value);
        foreach (var acc in accountsById.Values)
            if (acc.TenantId == tenantId && acc.CanonicalContactId != Guid.Empty)
                canonicalContactIds.Add(acc.CanonicalContactId);
        foreach (var role in primaryRoleByOpp.Values)
            if (role.TenantId == tenantId && role.CanonicalContactId != Guid.Empty)
                canonicalContactIds.Add(role.CanonicalContactId);

        var contactSummaries = await BatchResolveContactsAsync(contactReadService, canonicalContactIds, ct);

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
            string? contactName = null,
                accountName = null,
                primaryContactName = null;
            if (
                opp.CanonicalContactId.HasValue
                && contactSummaries.TryGetValue(opp.CanonicalContactId.Value, out var canonicalContactSummary)
                && !string.IsNullOrWhiteSpace(canonicalContactSummary.LegalNameEn)
            )
            {
                contactName = canonicalContactSummary.LegalNameEn;
                if (
                    string.Equals(
                        canonicalContactSummary.ContactKind,
                        "Organization",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    accountName = canonicalContactSummary.LegalNameEn;
                else if (
                    string.Equals(
                        canonicalContactSummary.ContactKind,
                        "Person",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    primaryContactName = canonicalContactSummary.LegalNameEn;
            }

            if (
                opp.AccountId.HasValue
                && accountsById.TryGetValue(opp.AccountId.Value, out var accountRef)
                && accountRef.TenantId == tenantId
                && contactSummaries.TryGetValue(accountRef.CanonicalContactId, out var accSummary)
                && !string.IsNullOrWhiteSpace(accSummary.LegalNameEn)
            )
            {
                accountName = accSummary.LegalNameEn;
                contactName ??= accSummary.LegalNameEn;
            }

            if (
                primaryRoleByOpp.TryGetValue(opp.Id, out var primaryRole)
                && contactSummaries.TryGetValue(primaryRole.CanonicalContactId, out var contactSummary)
                && !string.IsNullOrWhiteSpace(contactSummary.LegalNameEn)
            )
            {
                primaryContactName = contactSummary.LegalNameEn;
                contactName ??= contactSummary.LegalNameEn;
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
                contactName,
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
        ICrmContactDirectoryReadService? contactReadService,
        ICrmAccountContactRefRepository? accountRepository,
        ICrmTenantUserLookupReader? userLookupReader,
        ICrmTenantTeamLookupReader? teamLookupReader,
        CancellationToken ct
    ) =>
        CrmLeadAndAccountDisplayNameResolver.ResolveForLeadsAsync(
            tenantId,
            leads,
            contactReadService,
            accountRepository,
            userLookupReader,
            teamLookupReader,
            ct
        );

    public static async Task<
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>
    > BatchResolveContactsAsync(
        ICrmContactDirectoryReadService? contactReadService,
        IReadOnlyCollection<Guid> canonicalContactIds,
        CancellationToken ct
    )
    {
        if (contactReadService == null || canonicalContactIds.Count == 0)
            return new Dictionary<Guid, CrmContactMaskedSummaryDto>();

        var distinct = canonicalContactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
            return new Dictionary<Guid, CrmContactMaskedSummaryDto>();

        var batch = await contactReadService.GetContactSummariesAsync(distinct, ct);
        if (batch is { Count: > 0 })
            return batch;

        var dict = new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        foreach (var id in distinct)
        {
            var item = await contactReadService.GetContactSummaryAsync(id, ct);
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
        ICrmContactDirectoryReadService? contactReadService,
        IReadOnlyCollection<Guid> canonicalContactIds,
        CancellationToken ct
    )
    {
        if (contactReadService == null || canonicalContactIds.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();

        var distinct = canonicalContactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();

        var batch = await contactReadService.GetContactPointsBatchAsync(distinct, ct);
        if (batch is { Count: > 0 })
            return batch;

        var dict = new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();
        foreach (var id in distinct)
            dict[id] = await contactReadService.GetContactPointsAsync(id, ct);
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

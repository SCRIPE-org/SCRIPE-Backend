using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Enforces D4/B record-level visibility (<see cref="ICrmRecordVisibilityPolicy"/>) and
/// case-insensitive FLS alias expansion across all 5 CRM DataExchange export providers.
/// </summary>
internal static class CrmExportVisibilityHelper
{
    internal static readonly (string ColumnKey, string Alias)[] LeadAliases =
    [
        ("Company", "CompanyName"),
        ("Title", "Name"),
        ("Phone", "PhoneNumber"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] OpportunityAliases =
    [
        ("ExpectedCloseDate", "TargetCloseDate"),
        ("ExpectedCloseDate", "target_close_date"),
        ("ExpectedCloseDate", "close_date"),
        ("Rationale", "DirectCreateRationale"),
        ("Currency", "CurrencyCode"),
        ("Account", "AccountId"),
        ("Lead", "LeadId"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] AccountAliases =
    [
        ("OrganizationNameEn", "NameEn"),
        ("OrganizationNameAr", "NameAr"),
        ("PrimaryContact", "PrimaryContactPartyId"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] ContactAliases =
    [
        ("FullNameEn", "NameEn"),
        ("FullNameAr", "NameAr"),
        ("PrimaryAccount", "PrimaryAccountId"),
        ("JobTitleSnapshot", "JobTitle"),
    ];

    internal static readonly (string ColumnKey, string Alias)[] ActivityAliases =
    [
        ("Kind", "ActivityKind"),
        ("Notes", "BodyText"),
        ("OccurredAt", "OccurredAtUtc"),
    ];

    public static HashSet<string> ExpandRestrictedFields(
        IReadOnlySet<string> restricted,
        params (string ColumnKey, string Alias)[] aliasPairs
    )
    {
        var expanded = new HashSet<string>(restricted, StringComparer.OrdinalIgnoreCase);
        if (expanded.Count == 0)
            return expanded;

        foreach (var (columnKey, alias) in aliasPairs)
        {
            if (expanded.Contains(columnKey))
                expanded.Add(alias);
            else if (expanded.Contains(alias))
                expanded.Add(columnKey);
        }

        return expanded;
    }

    public static async Task<IQueryable<TEntity>?> TryApplyRecordVisibilityAsync<TEntity>(
        IQueryable<TEntity> baseQuery,
        Guid tenantId,
        CrmGrantEntityType entityType,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        CancellationToken ct
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (currentUser is null && visibilityPolicy is null)
            return baseQuery;

        if (!TryValidateActorContext(tenantId, currentUser, visibilityPolicy, out var callerUserId))
            return null;

        var activeGrants = await visibilityPolicy!.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            DateTime.UtcNow,
            entityType,
            ct
        );

        var predicate = visibilityPolicy.BuildVisibilityPredicate<TEntity>(
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            activeGrants
        );

        return baseQuery.Where(predicate);
    }

    public static async Task<IQueryable<CrmSalesActivity>?> TryApplyActivityVisibilityAsync(
        CRMDbContext db,
        IQueryable<CrmSalesActivity> baseQuery,
        Guid tenantId,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        CancellationToken ct
    )
    {
        if (currentUser is null && visibilityPolicy is null)
            return baseQuery;

        if (!TryValidateActorContext(tenantId, currentUser, visibilityPolicy, out var callerUserId))
            return null;

        var now = DateTime.UtcNow;
        var leadGrants = await visibilityPolicy!.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            now,
            CrmGrantEntityType.Lead,
            ct
        );
        var accountGrants = await visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            now,
            CrmGrantEntityType.Account,
            ct
        );
        var oppGrants = await visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            now,
            CrmGrantEntityType.Opportunity,
            ct
        );

        var visibleLeads = db
            .Leads.AsNoTracking()
            .Where(
                visibilityPolicy.BuildVisibilityPredicate<CrmLead>(
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    leadGrants
                )
            );
        var visibleAccounts = db
            .AccountPartyRefs.AsNoTracking()
            .Where(
                visibilityPolicy.BuildVisibilityPredicate<CrmAccountPartyRef>(
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    accountGrants
                )
            );
        var visibleOpps = db
            .Opportunities.AsNoTracking()
            .Where(
                visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    oppGrants
                )
            );

        return baseQuery.Where(a =>
            (a.LeadId.HasValue && visibleLeads.Any(l => l.Id == a.LeadId.Value))
            || (a.AccountId.HasValue && visibleAccounts.Any(acc => acc.Id == a.AccountId.Value))
            || (a.OpportunityId.HasValue && visibleOpps.Any(o => o.Id == a.OpportunityId.Value))
            || (
                !a.LeadId.HasValue
                && !a.AccountId.HasValue
                && !a.OpportunityId.HasValue
                && a.ActorUserId == callerUserId
            )
        );
    }

    private static bool TryValidateActorContext(
        Guid tenantId,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        out Guid callerUserId
    )
    {
        callerUserId = Guid.Empty;

        if (
            currentUser is null
            || !currentUser.IsAuthenticated
            || currentUser.Id is not Guid id
            || id == Guid.Empty
            || visibilityPolicy is null
        )
        {
            return false;
        }

        if (
            currentUser.EffectiveTenantId.HasValue
            && currentUser.EffectiveTenantId.Value != tenantId
        )
            return false;

        if (!currentUser.EffectiveTenantId.HasValue && currentUser.ClaimTenantId.HasValue)
            return false;

        callerUserId = id;
        return true;
    }
}

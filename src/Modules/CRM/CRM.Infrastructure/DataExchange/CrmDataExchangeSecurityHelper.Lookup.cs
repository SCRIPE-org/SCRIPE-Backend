using System.Linq.Expressions;
using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Cross-module entity lookup D4/B visibility helpers for <see cref="CrmDataExchangeSecurityHelper"/>.
/// </summary>
internal static partial class CrmDataExchangeSecurityHelper
{
    public static bool TryResolveLookupContext(
        EntityLookupScope scope,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        out Guid callerUserId,
        out IReadOnlyList<Guid> targetTenantIds
    )
    {
        callerUserId = Guid.Empty;
        targetTenantIds = Array.Empty<Guid>();

        if (
            currentUser is null
            || !currentUser.IsAuthenticated
            || currentUser.Id is not Guid uid
            || uid == Guid.Empty
            || visibilityPolicy is null
        )
        {
            return false;
        }

        if (currentUser.EffectiveTenantId.HasValue)
        {
            var effTenant = currentUser.EffectiveTenantId.Value;
            if (
                effTenant == Guid.Empty
                || (scope.TenantIds is not null && !scope.TenantIds.Contains(effTenant))
            )
            {
                return false;
            }

            callerUserId = uid;
            targetTenantIds = [effTenant];
            return true;
        }

        if (currentUser.ClaimTenantId.HasValue || scope.TenantIds is not { Count: > 0 })
        {
            return false;
        }

        var distinctTenants = scope.TenantIds.Where(t => t != Guid.Empty).Distinct().ToList();
        if (distinctTenants.Count == 0)
        {
            return false;
        }

        callerUserId = uid;
        targetTenantIds = distinctTenants;
        return true;
    }

    public static async Task<IQueryable<TEntity>?> TryApplyLookupVisibilityAsync<TEntity>(
        IQueryable<TEntity> baseQuery,
        EntityLookupScope scope,
        CrmGrantEntityType entityType,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        CancellationToken ct
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (
            !TryResolveLookupContext(
                scope,
                currentUser,
                visibilityPolicy,
                out var callerUserId,
                out var targetTenants
            )
        )
        {
            return null;
        }

        Expression<Func<TEntity, bool>>? combined = null;
        foreach (var tid in targetTenants)
        {
            var grants = await visibilityPolicy!.ResolveActiveGrantsAsync(
                tid,
                callerUserId,
                DateTime.UtcNow,
                entityType,
                ct
            );
            var pred = visibilityPolicy.BuildVisibilityPredicate<TEntity>(
                tid,
                callerUserId,
                Array.Empty<Guid>(),
                grants
            );
            combined = combined is null
                ? pred
                : CrmDisplayNameResolutionHelper.CombineOr(combined, pred);
        }

        return combined is null ? null : baseQuery.Where(combined);
    }

    public static async Task<IQueryable<CrmSalesActivity>?> TryApplyLookupActivityVisibilityAsync(
        CRMDbContext db,
        IQueryable<CrmSalesActivity> baseQuery,
        EntityLookupScope scope,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        CancellationToken ct
    )
    {
        if (
            !TryResolveLookupContext(
                scope,
                currentUser,
                visibilityPolicy,
                out var callerUserId,
                out var targetTenants
            )
        )
        {
            return null;
        }

        if (targetTenants.Count == 1)
        {
            return await CrmExportVisibilityHelper.TryApplyActivityVisibilityAsync(
                db,
                baseQuery,
                targetTenants[0],
                currentUser,
                visibilityPolicy,
                ct
            );
        }

        var perTenantQueries = new List<IQueryable<CrmSalesActivity>>(targetTenants.Count);
        foreach (var tid in targetTenants)
        {
            var filtered = await CrmExportVisibilityHelper.TryApplyActivityVisibilityAsync(
                db,
                baseQuery.Where(x => x.TenantId == tid),
                tid,
                currentUser,
                visibilityPolicy,
                ct
            );
            if (filtered is not null)
                perTenantQueries.Add(filtered);
        }

        if (perTenantQueries.Count == 0)
            return null;

        var unionQuery = perTenantQueries[0];
        for (var i = 1; i < perTenantQueries.Count; i++)
            unionQuery = unionQuery.Concat(perTenantQueries[i]);
        return unionQuery;
    }
}

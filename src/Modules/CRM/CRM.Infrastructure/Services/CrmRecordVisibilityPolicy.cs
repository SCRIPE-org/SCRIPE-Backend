using System.Linq.Expressions;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Server-authoritative enforcement of D4/B object, team, and manager grant visibility.
/// Evaluates:
/// 1. Owner scope (r.OwnerUserId == callerUserId)
/// 2. Assigned Team scope (r.OwnerTeamId != null && callerAssignedTeamIds.Contains(r.OwnerTeamId))
/// 3. Active Manager Grant (Team, OwnerUser, or Individual Record scope)
/// Zero read_all or tenant-wide escape paths exist.
/// </summary>
public sealed class CrmRecordVisibilityPolicy(CRMDbContext dbContext) : ICrmRecordVisibilityPolicy
{
    private readonly CRMDbContext _dbContext = dbContext;

    public Expression<Func<TEntity, bool>> BuildVisibilityPredicate<TEntity>(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants
    )
        where TEntity : class, ICrmScopedRecord
    {
        var teamIds = callerAssignedTeamIds.Concat(activeGrants.GrantedTeamIds).ToHashSet();
        var ownerIds = activeGrants.GrantedOwnerUserIds.ToHashSet();
        var recordIds = activeGrants.GrantedRecordIds.ToHashSet();

        return r =>
            r.TenantId == tenantId
            && !r.IsDeleted
            && (
                r.OwnerUserId == callerUserId
                || (r.OwnerTeamId != null && teamIds.Contains(r.OwnerTeamId.Value))
                || (r.OwnerUserId != null && ownerIds.Contains(r.OwnerUserId.Value))
                || recordIds.Contains(r.Id)
            );
    }

    public bool IsVisible<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        CrmActiveGrants activeGrants
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (record.TenantId != tenantId || record.IsDeleted)
        {
            return false;
        }

        // 1. Owner scope
        if (record.OwnerUserId.HasValue && record.OwnerUserId.Value == callerUserId)
        {
            return true;
        }

        // 2. Assigned Team scope or Manager Team Grant
        if (record.OwnerTeamId.HasValue)
        {
            Guid teamId = record.OwnerTeamId.Value;
            if (
                callerAssignedTeamIds.Contains(teamId)
                || activeGrants.GrantedTeamIds.Contains(teamId)
            )
            {
                return true;
            }
        }

        // 3. Manager OwnerUser Grant
        if (
            record.OwnerUserId.HasValue
            && activeGrants.GrantedOwnerUserIds.Contains(record.OwnerUserId.Value)
        )
        {
            return true;
        }

        // 4. Manager Individual Record Grant
        if (activeGrants.GrantedRecordIds.Contains(record.Id))
        {
            return true;
        }

        return false;
    }

    public async Task<CrmActiveGrants> ResolveActiveGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
    {
        var grants = await _dbContext
            .RecordManagerGrants.Where(g =>
                g.TenantId == tenantId
                && !g.IsDeleted
                && g.ManagerUserId == callerUserId
                && g.RevokedAtUtc == null
                && (g.ExpiresAtUtc == null || g.ExpiresAtUtc > utcNow)
            )
            .AsNoTracking()
            .ToListAsync(ct);

        var teamIds = new HashSet<Guid>();
        var ownerIds = new HashSet<Guid>();
        var recordIds = new HashSet<Guid>();

        foreach (var g in grants)
        {
            switch (g.ScopeKind)
            {
                case ManagerGrantScopeKind.Team when g.TargetTeamId.HasValue:
                    teamIds.Add(g.TargetTeamId.Value);
                    break;
                case ManagerGrantScopeKind.OwnerUser when g.TargetOwnerUserId.HasValue:
                    ownerIds.Add(g.TargetOwnerUserId.Value);
                    break;
                case ManagerGrantScopeKind.Record when g.TargetEntityId.HasValue:
                    if (!targetEntityType.HasValue || g.TargetEntityType == targetEntityType.Value)
                    {
                        recordIds.Add(g.TargetEntityId.Value);
                    }
                    break;
            }
        }

        return new CrmActiveGrants(teamIds, ownerIds, recordIds);
    }

    public async Task<bool> CanViewRecordAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerAssignedTeamIds,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
        where TEntity : class, ICrmScopedRecord
    {
        var grants = await ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            ct
        );
        return IsVisible(record, tenantId, callerUserId, callerAssignedTeamIds, grants);
    }
}

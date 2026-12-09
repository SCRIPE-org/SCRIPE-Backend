using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Batch existence and operational branch filtering methods for
/// <see cref="OrganizationCoreEntityExistenceChecker"/>.
/// </summary>
public sealed partial class OrganizationCoreEntityExistenceChecker
{
    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (
            currentUser is null
            || scopeAccessResolver is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityIds.Count == 0
        )
        {
            return new HashSet<Guid>();
        }

        if (
            tenantId is null
            && OrganizationBranchScopeHelper.ResolveEffectiveTenantId(currentUser) is null
            && !OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(currentUser)
        )
        {
            return new HashSet<Guid>();
        }

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "organization.legal-entity" => await ExistsLegalEntityBatchAsync(
                entityIds,
                tenantId,
                ct
            ),
            "organization.business-unit" => await ExistsBusinessUnitBatchAsync(
                entityIds,
                tenantId,
                ct
            ),
            "organization.branch" => await ExistsBranchBatchAsync(entityIds, tenantId, ct),
            "organization.site" => await ExistsSiteBatchAsync(entityIds, tenantId, ct),
            "organization.department" => await ExistsDepartmentBatchAsync(entityIds, tenantId, ct),
            "organization.team" => await ExistsTeamBatchAsync(entityIds, tenantId, ct),
            _ => new HashSet<Guid>(),
        };
    }

    private async Task<IReadOnlySet<Guid>> ExistsLegalEntityBatchAsync(
        IReadOnlyCollection<Guid> entityIds,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = await legalEntities.FindAsync(e => !e.IsDeleted && entityIds.Contains(e.Id), ct);
        return rows.Where(e => IsTenantAuthorized(e.TenantId, requestedTenantId))
            .Select(e => e.Id)
            .ToHashSet();
    }

    private async Task<IReadOnlySet<Guid>> ExistsBusinessUnitBatchAsync(
        IReadOnlyCollection<Guid> entityIds,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = await businessUnits.FindAsync(e => !e.IsDeleted && entityIds.Contains(e.Id), ct);
        return rows.Where(e => IsTenantAuthorized(e.TenantId, requestedTenantId))
            .Select(e => e.Id)
            .ToHashSet();
    }

    private async Task<IReadOnlySet<Guid>> ExistsBranchBatchAsync(
        IReadOnlyCollection<Guid> entityIds,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = await branches.FindAsync(e => !e.IsDeleted && entityIds.Contains(e.Id), ct);
        return await FilterByAccessibleBranchesAsync(
            rows.Where(b => IsTenantAuthorized(b.TenantId, requestedTenantId)),
            b => b.TenantId!.Value,
            b => b.Id,
            b => b.Id,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> ExistsSiteBatchAsync(
        IReadOnlyCollection<Guid> entityIds,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = await sites.FindAsync(e => !e.IsDeleted && entityIds.Contains(e.Id), ct);
        return await FilterByAccessibleBranchesAsync(
            rows.Where(s => IsTenantAuthorized(s.TenantId, requestedTenantId)),
            s => s.TenantId!.Value,
            s => s.BranchId,
            s => s.Id,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> ExistsDepartmentBatchAsync(
        IReadOnlyCollection<Guid> entityIds,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = await departments.FindAsync(e => !e.IsDeleted && entityIds.Contains(e.Id), ct);
        return await FilterByAccessibleBranchesAsync(
            rows.Where(d => IsTenantAuthorized(d.TenantId, requestedTenantId)),
            d => d.TenantId!.Value,
            d => d.BranchId,
            d => d.Id,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> ExistsTeamBatchAsync(
        IReadOnlyCollection<Guid> entityIds,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var teamRows = (await teams.FindAsync(e => !e.IsDeleted && entityIds.Contains(e.Id), ct))
            .Where(t => IsTenantAuthorized(t.TenantId, requestedTenantId))
            .ToList();
        if (teamRows.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var missingDeptIds = teamRows
            .Where(t => t.DepartmentNavigation is null)
            .Select(t => t.DepartmentId)
            .Distinct()
            .ToArray();
        var deptMap = new Dictionary<Guid, Department>();
        if (missingDeptIds.Length > 0)
        {
            var fetchedDepts = await departments.FindAsync(
                d => !d.IsDeleted && missingDeptIds.Contains(d.Id),
                ct
            );
            foreach (var d in fetchedDepts)
            {
                deptMap[d.Id] = d;
            }
        }

        var resolvedTeams = new List<(Guid Id, Guid TenantId, Guid BranchId)>();
        foreach (var team in teamRows)
        {
            var dept = team.DepartmentNavigation
                ?? (deptMap.TryGetValue(team.DepartmentId, out var loaded) ? loaded : null);
            if (dept is null || dept.IsDeleted || !IsTenantAuthorized(dept.TenantId, team.TenantId))
            {
                continue;
            }

            resolvedTeams.Add((team.Id, team.TenantId!.Value, dept.BranchId));
        }

        return await FilterByAccessibleBranchesAsync(
            resolvedTeams,
            x => x.TenantId,
            x => x.BranchId,
            x => x.Id,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> FilterByAccessibleBranchesAsync<T>(
        IEnumerable<T> items,
        Func<T, Guid> getTenantId,
        Func<T, Guid> getBranchId,
        Func<T, Guid> getEntityId,
        CancellationToken ct
    )
    {
        var list = items.ToList();
        if (list.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var result = new HashSet<Guid>();
        foreach (var group in list.GroupBy(getTenantId))
        {
            var tenantId = group.Key;
            if (
                await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                    scopeAccessResolver,
                    currentUser,
                    ct,
                    tenantId
                )
            )
            {
                foreach (var item in group)
                {
                    result.Add(getEntityId(item));
                }
                continue;
            }

            var candidateBranches = group
                .Select(getBranchId)
                .Where(b => b != Guid.Empty)
                .Distinct()
                .ToArray();
            if (candidateBranches.Length == 0)
            {
                continue;
            }

            var allowed = (
                await scopeAccessResolver!.GetAccessibleBranchIdsAsync(
                    tenantId,
                    candidateBranches,
                    OrganizationBranchScopeHelper.BranchOverridePermission,
                    ct
                )
            ).ToHashSet();

            foreach (var item in group)
            {
                if (allowed.Contains(getBranchId(item)))
                {
                    result.Add(getEntityId(item));
                }
            }
        }

        return result;
    }
}

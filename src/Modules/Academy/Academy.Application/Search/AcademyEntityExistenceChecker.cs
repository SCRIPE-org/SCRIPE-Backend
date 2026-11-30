using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Core.Application.Abstractions;

namespace Academy.Application.Search;

/// <summary>
/// Authoritative existence and read-scope checker for all 9 registered Academy entity types.
/// Enforces soft-delete filtering (<c>!IsDeleted</c>), tenant boundaries, and operational branch scope
/// for both cross-module existence verification and owned minor media authorization via
/// <see cref="IEntityReadAuthorizer"/>.
/// </summary>
public sealed class AcademyEntityExistenceChecker(
    IAcademyRepository<AcademySeason> seasons,
    IAcademyRepository<AcademyProgram> programs,
    IAcademyRepository<ProgramOffering> offerings,
    IAcademyRepository<AcademyAthlete> athletes,
    IAcademyRepository<AcademyTrial> trials,
    IAcademyRepository<AcademyEnrollment> enrollments,
    IAcademyRepository<TrainingGroup> groups,
    IAcademyRepository<TrainingSession> sessions,
    IAcademyRepository<ExternalLocation> locations,
    ICurrentUser currentUser,
    IOperationalScopeAccessResolver scopeAccessResolver
) : IEntityExistenceChecker
{
    private const string BranchOverridePermission = "branches.scope-override";

    /// <inheritdoc />
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "academy.season",
        "academy.program",
        "academy.offering",
        "academy.athlete",
        "academy.trial",
        "academy.enrollment",
        "academy.group",
        "academy.session",
        "academy.external-location",
    ];

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey) || entityId == Guid.Empty)
            return false;

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        var effectiveTenant = tenantId ?? currentUser.TenantId;
        if (tenantId is null && effectiveTenant is null && !currentUser.IsSystemProtectedAdmin)
            return false;

        return normalizedKey switch
        {
            "academy.season" => await ExistsSimpleAsync(seasons, entityId, tenantId, ct),
            "academy.program" => await ExistsSimpleAsync(programs, entityId, tenantId, ct),
            "academy.offering" => await ExistsOfferingAsync(entityId, tenantId, ct),
            "academy.athlete" => await ExistsAthleteAsync(entityId, tenantId, ct),
            "academy.trial" => await ExistsTrialAsync(entityId, tenantId, ct),
            "academy.enrollment" => await ExistsEnrollmentAsync(entityId, tenantId, ct),
            "academy.group" => await ExistsGroupAsync(entityId, tenantId, ct),
            "academy.session" => await ExistsSessionAsync(entityId, tenantId, ct),
            "academy.external-location" => await ExistsLocationAsync(entityId, tenantId, ct),
            _ => false,
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey) || entityIds.Count == 0)
            return new HashSet<Guid>();

        var idSet = entityIds.Where(id => id != Guid.Empty).ToHashSet();
        if (idSet.Count == 0)
            return new HashSet<Guid>();

        if (tenantId is null && currentUser.TenantId is null && !currentUser.IsSystemProtectedAdmin)
            return new HashSet<Guid>();

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "academy.season" => await ExistsSimpleBatchAsync(seasons, idSet, tenantId, ct),
            "academy.program" => await ExistsSimpleBatchAsync(programs, idSet, tenantId, ct),
            "academy.offering" => await ExistsOfferingBatchAsync(idSet, tenantId, ct),
            "academy.athlete" => await ExistsAthleteBatchAsync(idSet, tenantId, ct),
            "academy.trial" => await ExistsTrialBatchAsync(idSet, tenantId, ct),
            "academy.enrollment" => await ExistsEnrollmentBatchAsync(idSet, tenantId, ct),
            "academy.group" => await ExistsGroupBatchAsync(idSet, tenantId, ct),
            "academy.session" => await ExistsSessionBatchAsync(idSet, tenantId, ct),
            "academy.external-location" => await ExistsLocationBatchAsync(idSet, tenantId, ct),
            _ => new HashSet<Guid>(),
        };
    }

    private bool IsTenantAuthorized(Guid? entityTenantId, Guid? requestedTenantId)
    {
        if (entityTenantId is null || entityTenantId.Value == Guid.Empty)
            return false;

        if (requestedTenantId is { } explicitTenant)
            return entityTenantId.Value == explicitTenant
                && currentUser.CanAccessTenant(explicitTenant);

        return currentUser.CanAccessTenant(entityTenantId.Value);
    }

    private async Task<bool> IsBranchAuthorizedAsync(
        Guid entityTenantId,
        Guid? branchId,
        CancellationToken ct
    )
    {
        if (branchId is not { } validBranch || validBranch == Guid.Empty)
            return currentUser.IsSystemProtectedAdmin
                || currentUser.HasPermissionForTenant(BranchOverridePermission, entityTenantId);

        return await scopeAccessResolver.CanAccessBranchAsync(
            entityTenantId,
            validBranch,
            BranchOverridePermission,
            ct
        );
    }

    private async Task<HashSet<Guid>?> ResolveAccessibleBranchesAsync(
        Guid tenantId,
        IEnumerable<Guid> branchIds,
        CancellationToken ct
    )
    {
        var distinct = branchIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
            return [];

        var allowed = await scopeAccessResolver.GetAccessibleBranchIdsAsync(
            tenantId,
            distinct,
            BranchOverridePermission,
            ct
        );
        return allowed?.ToHashSet();
    }

    private async Task<TEntity?> FindSingleAsync<TEntity>(
        IAcademyRepository<TEntity> repo,
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
        where TEntity : Core.Domain.Primitives.AuditableEntity<Guid>,
            Core.Domain.Abstractions.ITenantAwareEntity
    {
        if (requestedTenantId is { } tid)
        {
            var matches = await repo.FindAsync(
                e => e.Id == entityId && e.TenantId == tid && !e.IsDeleted,
                ct
            );
            var row = matches.FirstOrDefault();
            return row is not null && IsTenantAuthorized(row.TenantId, requestedTenantId)
                ? row
                : null;
        }

        var ambient = await repo.GetByIdAsync(entityId, ct);
        if (ambient is null || ambient.IsDeleted)
            return null;

        return IsTenantAuthorized(ambient.TenantId, null) ? ambient : null;
    }

    private async Task<List<TEntity>> FindBatchAsync<TEntity>(
        IAcademyRepository<TEntity> repo,
        HashSet<Guid> ids,
        Guid? requestedTenantId,
        CancellationToken ct
    )
        where TEntity : Core.Domain.Primitives.AuditableEntity<Guid>,
            Core.Domain.Abstractions.ITenantAwareEntity
    {
        var rows = requestedTenantId is { } tid
            ? await repo.FindAsync(e => ids.Contains(e.Id) && e.TenantId == tid && !e.IsDeleted, ct)
            : await repo.FindAsync(e => ids.Contains(e.Id) && !e.IsDeleted, ct);

        return rows.Where(r => IsTenantAuthorized(r.TenantId, requestedTenantId)).ToList();
    }

    private async Task<bool> ExistsSimpleAsync<TEntity>(
        IAcademyRepository<TEntity> repo,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
        where TEntity : Core.Domain.Primitives.AuditableEntity<Guid>,
            Core.Domain.Abstractions.ITenantAwareEntity =>
        await FindSingleAsync(repo, entityId, tenantId, ct) is not null;

    private async Task<IReadOnlySet<Guid>> ExistsSimpleBatchAsync<TEntity>(
        IAcademyRepository<TEntity> repo,
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
        where TEntity : Core.Domain.Primitives.AuditableEntity<Guid>,
            Core.Domain.Abstractions.ITenantAwareEntity
    {
        var rows = await FindBatchAsync(repo, ids, tenantId, ct);
        return rows.Select(r => r.Id).ToHashSet();
    }

    private async Task<bool> ExistsOfferingAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(offerings, id, tenantId, ct);
        return row is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, row.BranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsOfferingBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(offerings, ids, tenantId, ct);
        return await FilterByEntityBranchAsync(
            rows,
            r => r.Id,
            r => r.TenantId!.Value,
            r => r.BranchId,
            ct
        );
    }

    private async Task<bool> ExistsAthleteAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(athletes, id, tenantId, ct);
        return row is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, row.PrimaryBranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsAthleteBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(athletes, ids, tenantId, ct);
        return await FilterByEntityBranchAsync(
            rows,
            r => r.Id,
            r => r.TenantId!.Value,
            r => r.PrimaryBranchId,
            ct
        );
    }

    private async Task<bool> ExistsTrialAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(trials, id, tenantId, ct);
        if (row is null)
            return false;

        var offering = await FindSingleAsync(offerings, row.OfferingId, row.TenantId, ct);
        return offering is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, offering.BranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsTrialBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(trials, ids, tenantId, ct);
        if (rows.Count == 0)
            return new HashSet<Guid>();

        var offeringIds = rows.Select(r => r.OfferingId).ToHashSet();
        var offeringMap = (await FindBatchAsync(offerings, offeringIds, tenantId, ct)).ToDictionary(
            o => o.Id
        );

        return await FilterByEntityBranchAsync(
            rows.Where(r => offeringMap.ContainsKey(r.OfferingId)),
            r => r.Id,
            r => r.TenantId!.Value,
            r => offeringMap[r.OfferingId].BranchId,
            ct
        );
    }

    private async Task<bool> ExistsEnrollmentAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(enrollments, id, tenantId, ct);
        if (row is null)
            return false;

        var offering = await FindSingleAsync(offerings, row.OfferingId, row.TenantId, ct);
        return offering is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, offering.BranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsEnrollmentBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(enrollments, ids, tenantId, ct);
        if (rows.Count == 0)
            return new HashSet<Guid>();

        var offeringIds = rows.Select(r => r.OfferingId).ToHashSet();
        var offeringMap = (await FindBatchAsync(offerings, offeringIds, tenantId, ct)).ToDictionary(
            o => o.Id
        );

        return await FilterByEntityBranchAsync(
            rows.Where(r => offeringMap.ContainsKey(r.OfferingId)),
            r => r.Id,
            r => r.TenantId!.Value,
            r => offeringMap[r.OfferingId].BranchId,
            ct
        );
    }

    private async Task<bool> ExistsGroupAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(groups, id, tenantId, ct);
        if (row is null)
            return false;

        var offering = await FindSingleAsync(offerings, row.OfferingId, row.TenantId, ct);
        return offering is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, offering.BranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsGroupBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(groups, ids, tenantId, ct);
        if (rows.Count == 0)
            return new HashSet<Guid>();

        var offeringIds = rows.Select(r => r.OfferingId).ToHashSet();
        var offeringMap = (await FindBatchAsync(offerings, offeringIds, tenantId, ct)).ToDictionary(
            o => o.Id
        );

        return await FilterByEntityBranchAsync(
            rows.Where(r => offeringMap.ContainsKey(r.OfferingId)),
            r => r.Id,
            r => r.TenantId!.Value,
            r => offeringMap[r.OfferingId].BranchId,
            ct
        );
    }

    private async Task<bool> ExistsSessionAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(sessions, id, tenantId, ct);
        return row is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, row.BranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsSessionBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(sessions, ids, tenantId, ct);
        return await FilterByEntityBranchAsync(
            rows,
            r => r.Id,
            r => r.TenantId!.Value,
            r => r.BranchId,
            ct
        );
    }

    private async Task<bool> ExistsLocationAsync(Guid id, Guid? tenantId, CancellationToken ct)
    {
        var row = await FindSingleAsync(locations, id, tenantId, ct);
        return row is not null
            && await IsBranchAuthorizedAsync(row.TenantId!.Value, row.BranchId, ct);
    }

    private async Task<IReadOnlySet<Guid>> ExistsLocationBatchAsync(
        HashSet<Guid> ids,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var rows = await FindBatchAsync(locations, ids, tenantId, ct);
        return await FilterByEntityBranchAsync(
            rows,
            r => r.Id,
            r => r.TenantId!.Value,
            r => r.BranchId,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> FilterByEntityBranchAsync<T>(
        IEnumerable<T> items,
        Func<T, Guid> idSelector,
        Func<T, Guid> tenantSelector,
        Func<T, Guid?> branchSelector,
        CancellationToken ct
    )
    {
        var list = items.ToList();
        if (list.Count == 0)
            return new HashSet<Guid>();

        var result = new HashSet<Guid>();
        foreach (var tenantGroup in list.GroupBy(tenantSelector))
        {
            var tenantId = tenantGroup.Key;
            var branchIds = tenantGroup
                .Select(branchSelector)
                .Where(b => b is { } val && val != Guid.Empty)
                .Select(b => b!.Value)
                .Distinct()
                .ToList();

            var allowUnassignedBranch =
                currentUser.IsSystemProtectedAdmin
                || currentUser.HasPermissionForTenant(BranchOverridePermission, tenantId);
            var allowedBranches = await ResolveAccessibleBranchesAsync(tenantId, branchIds, ct);
            foreach (var item in tenantGroup)
            {
                var branchId = branchSelector(item);
                if (
                    ((branchId is null || branchId == Guid.Empty) && allowUnassignedBranch)
                    || (
                        branchId is { } validBranch
                        && validBranch != Guid.Empty
                        && (allowedBranches is null || allowedBranches.Contains(validBranch))
                    )
                )
                {
                    result.Add(idSelector(item));
                }
            }
        }

        return result;
    }
}

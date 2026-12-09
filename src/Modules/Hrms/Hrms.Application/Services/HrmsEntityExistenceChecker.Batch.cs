using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Application.Services;

/// <summary>
/// Batch existence verification partial for HRMS entities under strict operational branch scope.
/// </summary>
public sealed partial class HrmsEntityExistenceChecker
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

        var idSet = entityIds.Where(id => id != Guid.Empty).ToHashSet();
        if (idSet.Count == 0)
        {
            return new HashSet<Guid>();
        }

        if (tenantId is null && currentUser.TenantId is null && !currentUser.IsSystemProtectedAdmin)
        {
            return new HashSet<Guid>();
        }

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "hrms.staff-member" => await ExistsStaffMemberBatchAsync(idSet, tenantId, ct),
            "hrms.employment-record" => await ExistsStaffOwnedBatchAsync(
                employmentRecords,
                e => e.StaffMemberId,
                idSet,
                tenantId,
                ct
            ),
            "hrms.staff-assignment" => await ExistsStaffOwnedBatchAsync(
                staffAssignments,
                e => e.StaffMemberId,
                idSet,
                tenantId,
                ct
            ),
            "hrms.staff-competency" => await ExistsStaffOwnedBatchAsync(
                staffCompetencies,
                e => e.StaffMemberId,
                idSet,
                tenantId,
                ct
            ),
            "hrms.qualification" => await ExistsStaffOwnedBatchAsync(
                qualifications,
                e => e.StaffMemberId,
                idSet,
                tenantId,
                ct
            ),
            "hrms.certification" => await ExistsStaffOwnedBatchAsync(
                certifications,
                e => e.StaffMemberId,
                idSet,
                tenantId,
                ct
            ),
            "hrms.staff-availability" => await ExistsStaffOwnedBatchAsync(
                staffAvailabilities,
                e => e.StaffMemberId,
                idSet,
                tenantId,
                ct
            ),
            "hrms.candidate" => await ExistsCandidateBatchAsync(idSet, tenantId, ct),
            _ => new HashSet<Guid>(),
        };
    }

    private async Task<IReadOnlySet<Guid>> ExistsStaffMemberBatchAsync(
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = (await staffMembers.FindAsync(e => idSet.Contains(e.Id) && !e.IsDeleted, ct))
            .Where(e => IsTenantAuthorized(e.TenantId, requestedTenantId))
            .ToList();

        return await FilterAuthorizedByBranchAsync(
            rows,
            r => r.Id,
            r => r.TenantId,
            r => r.HomeBranchId,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> ExistsCandidateBatchAsync(
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        if (candidates is null)
        {
            return new HashSet<Guid>();
        }

        var rows = (await candidates.FindAsync(e => idSet.Contains(e.Id) && !e.IsDeleted, ct))
            .Where(e => IsTenantAuthorized(e.TenantId, requestedTenantId))
            .ToList();

        return await FilterAuthorizedByBranchAsync(
            rows,
            r => r.Id,
            r => r.TenantId,
            r => r.IntendedBranchId,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> ExistsStaffOwnedBatchAsync<TEntity>(
        IRepository<TEntity, Guid> repo,
        Func<TEntity, string?> getStaffId,
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
        where TEntity : AuditableEntity<Guid>, ITenantAwareEntity
    {
        var rows = (await repo.FindAsync(e => idSet.Contains(e.Id) && !e.IsDeleted, ct))
            .Where(e => IsTenantAuthorized(e.TenantId, requestedTenantId))
            .ToList();
        if (rows.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var pairList = rows.Select(e => (Entity: e, StaffId: TryResolveStaffGuid(getStaffId(e))))
            .Where(p => p.StaffId.HasValue)
            .ToList();
        if (pairList.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var staffIds = pairList.Select(p => p.StaffId!.Value).Distinct().ToList();
        var staffMap = (await staffMembers.GetByIdsAsync(staffIds, ct))
            .Where(s => !s.IsDeleted)
            .ToDictionary(s => s.Id);

        var eligible = pairList
            .Where(p =>
                staffMap.TryGetValue(p.StaffId!.Value, out var staff)
                && IsTenantAuthorized(staff.TenantId, p.Entity.TenantId)
            )
            .Select(p => (p.Entity.Id, Staff: staffMap[p.StaffId!.Value]))
            .ToList();

        return await FilterAuthorizedByBranchAsync(
            eligible,
            x => x.Id,
            x => x.Staff.TenantId,
            x => x.Staff.HomeBranchId,
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> FilterAuthorizedByBranchAsync<TRow>(
        IReadOnlyList<TRow> rows,
        Func<TRow, Guid> getId,
        Func<TRow, Guid?> getTenantId,
        Func<TRow, Guid?> getBranchId,
        CancellationToken ct
    )
    {
        if (rows.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var result = new HashSet<Guid>();
        foreach (var tenantGroup in rows.GroupBy(getTenantId))
        {
            if (tenantGroup.Key is not { } tenantId || tenantId == Guid.Empty)
            {
                continue;
            }

            if (
                await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                    scopeAccessResolver,
                    currentUser,
                    ct,
                    tenantId
                )
            )
            {
                foreach (var row in tenantGroup)
                {
                    result.Add(getId(row));
                }
                continue;
            }

            var candidateBranches = tenantGroup
                .Select(getBranchId)
                .Where(b => b.HasValue && b.Value != Guid.Empty)
                .Select(b => b!.Value)
                .Distinct()
                .ToList();
            if (candidateBranches.Count == 0)
            {
                continue;
            }

            var allowed = (
                await scopeAccessResolver!.GetAccessibleBranchIdsAsync(
                    tenantId,
                    candidateBranches,
                    HrmsBranchScopeHelper.BranchOverridePermission,
                    ct
                )
            ).ToHashSet();

            foreach (var row in tenantGroup)
            {
                var branchId = getBranchId(row);
                if (branchId.HasValue && allowed.Contains(branchId.Value))
                {
                    result.Add(getId(row));
                }
            }
        }

        return result;
    }
}

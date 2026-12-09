using Academy.Application.Security;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Security;

/// <summary>
/// Server-side assignment guard backed by the neutral personnel directory and Academy group/session coach tables.
/// Always fails closed when the caller lacks an authenticated user ID, tenant scope, or active personnel record.
/// </summary>
public sealed class AcademyAssignmentScopeGuard(
    AcademyDbContext db,
    ICurrentUser currentUser,
    IPersonnelDirectoryReader staffReader
) : IAcademyAssignmentScopeGuard
{
    public bool IsAssignmentRestricted(
        string permission,
        string? expansionPermission = SessionAccessPolicy.ViewAll
    )
    {
        if (currentUser.IsSystemProtectedAdmin)
            return false;

        if (
            !currentUser.Id.HasValue
            || currentUser.Id == Guid.Empty
            || !currentUser.HasPermission(permission)
        )
            return true;

        var scope = currentUser.PermissionScopes?.GetValueOrDefault(permission);
        if (string.Equals(scope, "own", StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.IsNullOrWhiteSpace(expansionPermission))
            return false;

        if (!currentUser.HasPermission(expansionPermission))
            return true;

        var expansionScope = currentUser.PermissionScopes?.GetValueOrDefault(expansionPermission);
        return string.Equals(expansionScope, "own", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<Guid?> GetCurrentStaffMemberIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || !currentUser.CanAccessTenant(tenantId))
            return null;

        if (!currentUser.Id.HasValue || currentUser.Id == Guid.Empty)
            return null;

        return await staffReader.GetActivePersonnelIdForUserAsync(
            tenantId,
            currentUser.Id.Value,
            ct
        );
    }

    public async Task<IReadOnlyList<Guid>> GetAssignedGroupIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return [];

        return await db
            .GroupCoaches.AsNoTracking()
            .Where(gc =>
                gc.TenantId == tenantId
                && gc.StaffMemberId == staffId.Value
                && gc.UnassignedDate == null
            )
            .Select(gc => gc.GroupId)
            .Distinct()
            .ToListAsync(ct);
    }

    public async Task<IReadOnlySet<Guid>> GetAssignedAthleteIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return new HashSet<Guid>();

        var ids = await (
            from gm in db.GroupMemberships.AsNoTracking()
            join gc in db.GroupCoaches.AsNoTracking() on gm.GroupId equals gc.GroupId
            where
                gm.TenantId == tenantId
                && gm.Status == GroupMembershipStatus.Active
                && gm.EndDate == null
                && gc.TenantId == tenantId
                && gc.StaffMemberId == staffId.Value
                && gc.UnassignedDate == null
            select gm.AthleteId
        )
            .Distinct()
            .ToListAsync(ct);

        return ids.ToHashSet();
    }

    public async Task<bool> IsAssignedCoachForGroupAsync(
        Guid tenantId,
        Guid groupId,
        CancellationToken ct = default
    )
    {
        if (groupId == Guid.Empty)
            return false;

        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return false;

        return await db
            .GroupCoaches.AsNoTracking()
            .AnyAsync(
                gc =>
                    gc.TenantId == tenantId
                    && gc.GroupId == groupId
                    && gc.StaffMemberId == staffId.Value
                    && gc.UnassignedDate == null,
                ct
            );
    }

    public async Task<bool> IsAssignedCoachForSessionAsync(
        Guid tenantId,
        Guid sessionId,
        CancellationToken ct = default
    )
    {
        if (sessionId == Guid.Empty)
            return false;

        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return false;

        return await db
            .SessionCoaches.AsNoTracking()
            .AnyAsync(
                sc =>
                    sc.TenantId == tenantId
                    && sc.SessionId == sessionId
                    && sc.StaffMemberId == staffId.Value,
                ct
            );
    }

    public async Task<bool> IsAssignedCoachForAthleteAsync(
        Guid tenantId,
        Guid athleteId,
        CancellationToken ct = default
    )
    {
        if (athleteId == Guid.Empty)
            return false;

        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return false;

        return await (
            from gm in db.GroupMemberships.AsNoTracking()
            join gc in db.GroupCoaches.AsNoTracking() on gm.GroupId equals gc.GroupId
            where
                gm.TenantId == tenantId
                && gm.AthleteId == athleteId
                && gm.Status == GroupMembershipStatus.Active
                && gm.EndDate == null
                && gc.TenantId == tenantId
                && gc.StaffMemberId == staffId.Value
                && gc.UnassignedDate == null
            select gm.Id
        ).AnyAsync(ct);
    }

    public async Task<bool> IsAssignedCoachForEnrollmentAsync(
        Guid tenantId,
        Guid enrollmentId,
        CancellationToken ct = default
    )
    {
        if (enrollmentId == Guid.Empty)
            return false;

        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return false;

        return await (
            from gm in db.GroupMemberships.AsNoTracking()
            join gc in db.GroupCoaches.AsNoTracking() on gm.GroupId equals gc.GroupId
            where
                gm.TenantId == tenantId
                && gm.EnrollmentId == enrollmentId
                && gm.Status == GroupMembershipStatus.Active
                && gm.EndDate == null
                && gc.TenantId == tenantId
                && gc.StaffMemberId == staffId.Value
                && gc.UnassignedDate == null
            select gm.Id
        ).AnyAsync(ct);
    }

    public async Task<bool> IsAssignedCoachForTrialAsync(
        Guid tenantId,
        Guid trialId,
        CancellationToken ct = default
    )
    {
        if (trialId == Guid.Empty)
            return false;

        var staffId = await GetCurrentStaffMemberIdAsync(tenantId, ct);
        if (!staffId.HasValue)
            return false;

        var isEvaluatingCoach = await db
            .Trials.AsNoTracking()
            .AnyAsync(
                t =>
                    t.TenantId == tenantId
                    && t.Id == trialId
                    && t.EvaluatingCoachId == staffId.Value,
                ct
            );

        if (isEvaluatingCoach)
            return true;

        return await (
            from t in db.Trials.AsNoTracking()
            join tg in db.TrainingGroups.AsNoTracking() on t.OfferingId equals tg.OfferingId
            join gc in db.GroupCoaches.AsNoTracking() on tg.Id equals gc.GroupId
            where
                t.TenantId == tenantId
                && t.Id == trialId
                && tg.TenantId == tenantId
                && gc.TenantId == tenantId
                && gc.StaffMemberId == staffId.Value
                && gc.UnassignedDate == null
            select t.Id
        ).AnyAsync(ct);
    }
}

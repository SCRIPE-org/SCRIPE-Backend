using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Default <see cref="IStaffReader"/>: delegates to <see cref="IStaffMemberRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>staff.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>staffId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class StaffReader : IStaffReader
{
    private readonly IStaffMemberRepository _repository;
    private readonly IStaffAssignmentRepository? _assignmentRepository;
    private readonly IIdEncryptionService? _idEncryption;

    public StaffReader(
        IStaffMemberRepository repository,
        IStaffAssignmentRepository? assignmentRepository = null,
        IIdEncryptionService? idEncryption = null
    )
    {
        _repository = repository;
        _assignmentRepository = assignmentRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<StaffSummary>> GetByIdAsync(
        Guid tenantId,
        Guid staffId,
        CancellationToken ct = default
    )
    {
        var staff = await _repository.GetByIdAsync(staffId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (staff is null || staff.TenantId != tenantId)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced staff member was not found."
            );
        }

        var fullName = staff.DisplayName;
        return new StaffSummary(
            staff.Id,
            tenantId,
            fullName,
            staff.Email,
            staff.IsActive,
            staff.IdentityUserId
        );
    }

    public async Task<Guid?> GetActiveStaffIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
            return null;

        var links = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IdentityUserId == identityUserId
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => staff.Id)
            .Take(2)
            .ToListAsync(ct);
        return links.Count == 1 ? links[0] : null;
    }

    public async Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return Array.Empty<Guid>();
        }

        var staffRows = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IdentityUserId == identityUserId
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => new { staff.Id, staff.HomeBranchId })
            .ToListAsync(ct);

        if (staffRows.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var unitIds = new HashSet<Guid>();
        foreach (var row in staffRows)
        {
            if (row.HomeBranchId.HasValue && row.HomeBranchId.Value != Guid.Empty)
            {
                unitIds.Add(row.HomeBranchId.Value);
            }
        }

        if (_assignmentRepository is null)
        {
            return unitIds;
        }

        var staffIdSet = staffRows.Select(r => r.Id).ToHashSet();
        var utcNow = DateTime.UtcNow;

        var activeAssignments = await _assignmentRepository
            .AsNoTracking()
            .Where(assignment =>
                assignment.TenantId == tenantId
                && !assignment.IsDeleted
                && assignment.ValidFrom <= utcNow
                && (!assignment.ValidTo.HasValue || assignment.ValidTo.Value >= utcNow)
            )
            .Select(assignment => new { assignment.StaffMemberId, assignment.OrganizationUnitId })
            .ToListAsync(ct);

        if (activeAssignments.Count == 0)
        {
            return unitIds;
        }
        foreach (var assignment in activeAssignments)
        {
            var resolvedStaffId = TryResolveGuid(assignment.StaffMemberId);
            if (!resolvedStaffId.HasValue || !staffIdSet.Contains(resolvedStaffId.Value))
            {
                continue;
            }

            var resolvedUnitId = TryResolveGuid(assignment.OrganizationUnitId);
            if (resolvedUnitId.HasValue && resolvedUnitId.Value != Guid.Empty)
            {
                unitIds.Add(resolvedUnitId.Value);
            }
        }

        return unitIds;
    }

    public async Task<IReadOnlySet<Guid>> GetAssignedDepartmentIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var staffRows = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IdentityUserId == identityUserId
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => new { staff.PrimaryDepartmentId, staff.AdditionalDepartmentIds })
            .ToListAsync(ct);

        var departments = new HashSet<Guid>();
        foreach (var row in staffRows)
        {
            if (row.PrimaryDepartmentId.HasValue && row.PrimaryDepartmentId.Value != Guid.Empty)
            {
                departments.Add(row.PrimaryDepartmentId.Value);
            }

            if (row.AdditionalDepartmentIds is { Count: > 0 })
            {
                foreach (var deptId in row.AdditionalDepartmentIds)
                {
                    if (deptId != Guid.Empty)
                    {
                        departments.Add(deptId);
                    }
                }
            }
        }

        return departments;
    }

    public async Task<IReadOnlySet<Guid>> GetSubordinateUserIdsAsync(
        Guid tenantId,
        Guid managerIdentityUserId,
        int maxDepth = 1,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || managerIdentityUserId == Guid.Empty || maxDepth <= 0)
        {
            return new HashSet<Guid>();
        }

        var boundedDepth = Math.Clamp(maxDepth, 1, 10);

        // Single tenant-scoped projection for cycle-safe BFS traversal (bounded by tenant staff count).
        var tenantStaff = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => new
            {
                staff.Id,
                staff.IdentityUserId,
                staff.DirectManagerId,
            })
            .ToListAsync(ct);

        var managerStaffIds = tenantStaff
            .Where(s => s.IdentityUserId == managerIdentityUserId)
            .Select(s => s.Id)
            .ToHashSet();

        if (managerStaffIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var childrenByManager = tenantStaff
            .Where(s => s.DirectManagerId.HasValue)
            .GroupBy(s => s.DirectManagerId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var visitedStaff = new HashSet<Guid>(managerStaffIds);
        var subordinateUsers = new HashSet<Guid>();
        var frontier = new Queue<(Guid StaffId, int Depth)>();

        foreach (var rootId in managerStaffIds)
        {
            frontier.Enqueue((rootId, 0));
        }

        while (frontier.Count > 0)
        {
            var (currentStaffId, depth) = frontier.Dequeue();
            if (depth >= boundedDepth)
            {
                continue;
            }

            if (!childrenByManager.TryGetValue(currentStaffId, out var directReports))
            {
                continue;
            }

            foreach (var report in directReports)
            {
                if (!visitedStaff.Add(report.Id))
                {
                    continue; // Cycle guard
                }

                if (
                    report.IdentityUserId.HasValue
                    && report.IdentityUserId.Value != Guid.Empty
                    && report.IdentityUserId.Value != managerIdentityUserId
                )
                {
                    subordinateUsers.Add(report.IdentityUserId.Value);
                }

                if (depth + 1 < boundedDepth)
                {
                    frontier.Enqueue((report.Id, depth + 1));
                }
            }
        }

        return subordinateUsers;
    }

    public async Task<Guid?> GetManagerUserIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return null;
        }

        var managerStaffId = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IdentityUserId == identityUserId
                && staff.IsActive
                && !staff.IsDeleted
                && staff.DirectManagerId != null
            )
            .Select(staff => staff.DirectManagerId)
            .FirstOrDefaultAsync(ct);

        if (!managerStaffId.HasValue || managerStaffId.Value == Guid.Empty)
        {
            return null;
        }

        return await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.Id == managerStaffId.Value
                && staff.IsActive
                && !staff.IsDeleted
            )
            .Select(staff => staff.IdentityUserId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlySet<Guid>> GetColleagueUserIdsInSameBranchesAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var callerBranches = (
            await GetAssignedOrganizationUnitIdsForUserAsync(tenantId, identityUserId, ct)
        ).ToHashSet();

        if (callerBranches.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var tenantStaff = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IsActive
                && !staff.IsDeleted
                && staff.IdentityUserId != null
            )
            .Select(staff => new
            {
                staff.Id,
                staff.IdentityUserId,
                staff.HomeBranchId,
            })
            .ToListAsync(ct);

        var colleagueUserIds = new HashSet<Guid>();
        var userIdByStaffId = new Dictionary<Guid, Guid>();
        foreach (var s in tenantStaff)
        {
            if (!s.IdentityUserId.HasValue || s.IdentityUserId.Value == Guid.Empty)
            {
                continue;
            }

            userIdByStaffId[s.Id] = s.IdentityUserId.Value;
            if (
                s.HomeBranchId.HasValue
                && callerBranches.Contains(s.HomeBranchId.Value)
                && s.IdentityUserId.Value != identityUserId
            )
            {
                colleagueUserIds.Add(s.IdentityUserId.Value);
            }
        }

        if (_assignmentRepository is not null && userIdByStaffId.Count > 0)
        {
            var utcNow = DateTime.UtcNow;
            var activeAssignments = await _assignmentRepository
                .AsNoTracking()
                .Where(assignment =>
                    assignment.TenantId == tenantId
                    && !assignment.IsDeleted
                    && assignment.ValidFrom <= utcNow
                    && (!assignment.ValidTo.HasValue || assignment.ValidTo.Value >= utcNow)
                )
                .Select(assignment => new
                {
                    assignment.StaffMemberId,
                    assignment.OrganizationUnitId,
                })
                .ToListAsync(ct);

            foreach (var assignment in activeAssignments)
            {
                var unitId = TryResolveGuid(assignment.OrganizationUnitId);
                if (!unitId.HasValue || !callerBranches.Contains(unitId.Value))
                {
                    continue;
                }

                var staffId = TryResolveGuid(assignment.StaffMemberId);
                if (
                    staffId.HasValue
                    && userIdByStaffId.TryGetValue(staffId.Value, out var uid)
                    && uid != identityUserId
                )
                {
                    colleagueUserIds.Add(uid);
                }
            }
        }

        return colleagueUserIds;
    }

    public async Task<IReadOnlySet<Guid>> GetColleagueUserIdsInSameDepartmentsAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        var callerDepts = await GetAssignedDepartmentIdsForUserAsync(tenantId, identityUserId, ct);
        if (callerDepts.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var tenantStaff = await _repository
            .AsNoTracking()
            .Where(staff =>
                staff.TenantId == tenantId
                && staff.IsActive
                && !staff.IsDeleted
                && staff.IdentityUserId != null
            )
            .Select(staff => new
            {
                staff.IdentityUserId,
                staff.PrimaryDepartmentId,
                staff.AdditionalDepartmentIds,
            })
            .ToListAsync(ct);

        var colleagueUserIds = new HashSet<Guid>();
        foreach (var s in tenantStaff)
        {
            if (
                !s.IdentityUserId.HasValue
                || s.IdentityUserId.Value == Guid.Empty
                || s.IdentityUserId.Value == identityUserId
            )
            {
                continue;
            }

            if (
                s.PrimaryDepartmentId.HasValue
                && callerDepts.Contains(s.PrimaryDepartmentId.Value)
            )
            {
                colleagueUserIds.Add(s.IdentityUserId.Value);
                continue;
            }

            if (
                s.AdditionalDepartmentIds is { Count: > 0 }
                && s.AdditionalDepartmentIds.Any(callerDepts.Contains)
            )
            {
                colleagueUserIds.Add(s.IdentityUserId.Value);
            }
        }

        return colleagueUserIds;
    }

    private Guid? TryResolveGuid(string? rawOrEncrypted)
    {
        if (string.IsNullOrWhiteSpace(rawOrEncrypted))
        {
            return null;
        }

        var decrypted = _idEncryption?.TryDecrypt(rawOrEncrypted);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            return decrypted.Value;
        }

        return Guid.TryParse(rawOrEncrypted.Trim(), out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;
    }
}
